using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Specs.Core;
using Specs.Models;
using Specs.Services;

// Lo mínimo de WPF y de Windows que piden los archivos enlazados.
namespace System.Windows
{
    public sealed class Application { public static Application? Current => null; public Threading.Dispatcher Dispatcher => new(); }
}
namespace System.Windows.Threading { public sealed class Dispatcher { public void BeginInvoke(Action a) => a(); } }
namespace Specs.Services
{
    public static class MemoryOptimizer
    {
        public sealed record Memory(ulong TotalBytes, ulong UsedBytes, double UsedPercent);
        public static Memory Snapshot() => new(16UL << 30, 8UL << 30, 50);
    }
}

static class P
{
    static int total, fails;
    static void Check(bool ok, string what) { total++; if (!ok) fails++; if (!ok) Console.WriteLine($"FAIL {what}"); else Console.WriteLine($"OK   {what}"); }
    static void Eq<T>(T got, T want, string what) => Check(EqualityComparer<T>.Default.Equals(got, want), $"{what}: {got}" + (EqualityComparer<T>.Default.Equals(got, want) ? "" : $" (esperado {want})"));

    static int Main()
    {
        var root = Source();
        Reglas();
        Informes();
        Preferencias(root);
        Enlace();
        Avisos();
        Console.WriteLine($"\n{total - fails}/{total} pruebas OK");
        return fails == 0 ? 0 : 1;
    }

    static string Source()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            for (var d = new DirectoryInfo(start); d is not null; d = d.Parent)
                if (Directory.Exists(Path.Combine(d.FullName, "src", "SPECS"))) return Path.Combine(d.FullName, "src", "SPECS");
        throw new DirectoryNotFoundException("src/SPECS");
    }

    // ---------------------------------------------------------------- reglas de texto
    static void Reglas()
    {
        var s = new Scrubber(new SensitiveValue[]
        {
            new("PC-DE-PRUEBA", "nombre del equipo"), new("anagarcia", "nombre de usuario"), new("Ana", "nombre de usuario", true),
            new("Red de los García", "nombre de la red Wi-Fi"), new("WD-XYZ123456", "número de serie"),
            new("Admin", "nombre de usuario"), new("Default string", "número de serie"), new("00000000", "número de serie"), new("ab", "dominio"),
        });
        Eq(s.Text("Equipo pc-de-prueba de ANAGARCIA"), "Equipo oculto de oculto", "datos conocidos sin mirar mayúsculas");
        Eq(s.Text("Semana de Ana"), "Semana de oculto", "un nombre corto solo como palabra suelta");
        Eq(s.Text("Administrador Admin Default string 00000000 ab"), "Administrador Admin Default string 00000000 ab", "cuentas genéricas y rellenos no son datos");
        Eq(s.Text("MAC 00:1A:2B:3C:4D:5E y 00-1a-2b-3c-4d-5e"), "MAC oculto y oculto", "MAC");
        Eq(s.Text("192.168.0.14, 181.45.3.2 y 8.8.8.8."), "oculto, oculto y oculto.", "IPv4 privada y pública");
        Eq(s.Text("fe80::1c2b:3aff:fe4d:5e6f%12 y 2800:810:42a:1::1"), "oculto y oculto", "IPv6");
        Eq(s.Text("A las 12:34:56 del día"), "A las 12:34:56 del día", "una hora no es IPv6");
        Eq(s.Text("correo ana.g@example.com fin"), "correo oculto fin", "correo");
        Eq(s.Text("S-1-5-21-1111111111-222222222-333333333-1001"), "oculto", "SID");
        Eq(s.Text("{3f2504e0-4f89-11d3-9a0c-0305e82c3301}"), "{oculto}", "UUID");
        Eq(s.Text("ABCDE-12345-FGHIJ-67890-KLMNO"), "oculto", "clave de producto");
        var users = @"C:\Users\";
        Eq(s.Text(users + @"otra persona\Documents\a.txt"), users + @"oculto\Documents\a.txt", "carpeta de usuario");
        Eq(s.Text("c:/users/" + "pepe/x"), "c:/users/oculto/x", "carpeta de usuario con barras comunes");
        Eq(s.Text(@"en \\SERVIDOR\compartida\x.iso ahora"), "en oculto ahora", "ruta de red");
        Eq(s.Field("Versión del controlador", "31.0.15.3623"), "31.0.15.3623", "una versión no es una IP (no puede serlo)");
        Eq(s.Field("Versión del controlador", "10.0.1.20"), "10.0.1.20", "una versión con forma de IP se respeta por el nombre del campo");
        Eq(s.Field("Firmware", "1.2.3.4"), "1.2.3.4", "firmware");
        Eq(s.Text("Controlador 10.0.1.20"), "Controlador 10.0.1.20", "versión nombrada en el texto");
        Eq(s.Field("IPv4", "10.0.0.2, 10.0.0.3"), "oculto", "campo personal entero");
        Eq(s.Field("IPv4", "—"), "—", "campo vacío");
        Eq(s.Field("Proveedor", "Fibra Sur"), "oculto", "proveedor");
        Eq(s.Leaks("todo oculto en " + users + "oculto").Count, 0, "lo reemplazado no cuenta como fuga");
        Check(s.Leaks("quedó pc-de-prueba").SequenceEqual(new[] { "nombre del equipo" }), "la revisión final encuentra un dato conocido");
        Check(s.Leaks("x 00:1A:2B:3C:4D:5E").Contains("dirección MAC"), "la revisión final encuentra una MAC");
        Check(s.Leaks(users + "juan").Contains("carpeta de usuario"), "la revisión final encuentra una carpeta de usuario");
        var app = new Scrubber(new[] { new SensitiveValue("OPTIMUS", "nombre del equipo") });
        Eq(app.Leaks("SPECS OPTIMUS - Informe").Count, 0, "el nombre del programa no es una fuga");
        Eq(new Scrubber(Array.Empty<SensitiveValue>(), "hidden").Text("Name (N/S 123ABC)"), "Name (N/S hidden)", "número de serie de monitor");
    }

    // ---------------------------------------------------------------- informes completos
    static readonly string[] Secrets =
    {
        "PC-DE-PRUEBA", "anagarcia", "Ana García", "García", "SERIE-PLACA-991", "SERIE-DIMM-4471", "SERIE-DISCO-77812", "MONSER9981",
        "BATSER-5521", "00:1A:2B:3C:4D:5E", "001A2B3C4D5E", "192.168.0.14", "181.45.3.2", "2800:810:42a:1::1", "Red de los García Ñandú 5G",
        "BFEBFBFF000906EA", "Fibra Sur Telecom", "EZE9", "VPN de la oficina García", "iPhone de anagarcia", "ana.g@example.com",
        "Fotos de Ana", "3f2504e0-4f89-11d3-9a0c-0305e82c3301",
    };

    static ReportData Report()
    {
        var users = @"C:\Users\";
        var disk = new StorageDevice
        {
            Model = "SSD Prueba 1TB", Serial = "SERIE-DISCO-77812", Firmware = "1.0.2.3", Interface = "NVMe", IsNvme = true, IsSsd = true,
            SizeBytes = 1UL << 40, HealthPercent = 93, HealthLabel = "Excelente", SmartStatus = "OK", TemperatureC = 41, PowerOnHours = 1200, HostWrittenTb = 12.5,
        };
        disk.HealthNotes.Add("Copia en " + users + @"anagarcia\AppData de PC-DE-PRUEBA");
        disk.SmartAttributes.Add(new SmartAttribute { Id = 5, Name = "Sectores reasignados", Current = 100, Worst = 100, RawValue = 0 });
        InfoGroup G(string title, params (string, string)[] items)
        {
            var g = new InfoGroup(title);
            foreach (var (n, v) in items) g.Add(n, v, Severity.Good);
            return g;
        }
        return new ReportData
        {
            ComputerName = "PC-DE-PRUEBA", UserName = "anagarcia",
            Sections = new()
            {
                ["CPU"] = new() { G("Procesador", ("Modelo", "CPU de prueba @ 3.60GHz"), ("ID del procesador", "BFEBFBFF000906EA")) },
                ["Placa madre y firmware"] = new() { G("Placa madre y firmware", ("Número de serie", "SERIE-PLACA-991"), ("Versión del BIOS", "1.2.3.4"), ("Modelo del equipo", "B550")) },
                ["Memoria"] = new() { G("Módulo 1 — DIMM_A1", ("Número de serie", "SERIE-DIMM-4471"), ("Capacidad", "16 GB")) },
                ["Gráficos"] = new() { G("Placa de prueba", ("Versión del controlador", "31.0.15.3623")), G("Monitores", ("Monitor 1", "Pantalla X (N/S MONSER9981)")) },
                ["Sistema operativo"] = new() { G("Sistema operativo", ("Nombre del equipo", "PC-DE-PRUEBA"), ("Usuario registrado", "Ana García"), ("Compilación", "22631.4602 (23H2)")) },
                ["Red"] = new()
                {
                    G("Wi-Fi — Adaptador de prueba", ("Dirección MAC", "00:1A:2B:3C:4D:5E"), ("IPv4", "192.168.0.14"), ("Puerta de enlace", "192.168.0.1"),
                        ("DNS", "181.45.3.2"), ("Servidor DHCP", "192.168.0.1"), ("SSID Wi-Fi", "Red de los García Ñandú 5G")),
                    G("VPN de la oficina García — Adaptador virtual", ("Dirección MAC", "00:FF:2B:3C:4D:5E"), ("IPv4", "")),
                    G("Prueba de velocidad (última)", ("Bajada", "300 Mbps"), ("Servidor (Cloudflare)", "EZE9"), ("Proveedor", "Fibra Sur Telecom")),
                },
                ["USB y audio"] = new()
                {
                    G("Dispositivos USB", ("iPhone de anagarcia", "Apple"), ("Disco (001A2B3C4D5E)", "ana.g@example.com {3f2504e0-4f89-11d3-9a0c-0305e82c3301}")),
                    G("Batería", ("Número de serie", "BATSER-5521")),
                },
                ["Sensores"] = new() { G("VPN de la oficina García", ("Dirección", "2800:810:42a:1::1"), ("Origen", users + @"anagarcia\sensor.dll en la PC de Ana García")) },
            },
            Storage = new() { disk },
            DiskBenchmark = new DiskBenchmarkResult { TargetDrive = users + @"anagarcia\Fotos de Ana", SeqReadMBps = 3000, SeqWriteMBps = 2000 },
            CpuBenchmark = new CpuBenchmarkResult { SingleCoreScore = 1000, MultiCoreScore = 8000 },
            RamBenchmark = new RamBenchmarkResult { CopyBandwidthGBps = 20, LatencyNs = 70 },
            Score = new SystemScore
            {
                Overall = 80,
                Entries = new() { new ScoreEntry { Name = "Disco", Score = 90, Detail = "SERIE-DISCO-77812 en buen estado" } },
                Recommendations = new() { new Recommendation { Text = "Liberá espacio en " + users + @"anagarcia\Downloads" } },
            },
        };
    }

    static void Informes()
    {
        var known = new SensitiveValue[]
        {
            new("PC-DE-PRUEBA", "nombre del equipo"), new("anagarcia", "nombre de usuario"), new("Ana García", "nombre de usuario"),
            new("Ana", "nombre de usuario", true), new("García", "nombre de usuario", true),
        };
        var dir = Directory.CreateTempSubdirectory("privacidad").FullName;
        foreach (var lang in new[] { "es", "en" })
        {
            L.Init(lang);
            foreach (var ext in new[] { "txt", "html", "json", "csv", "pdf" })
            {
                var path = Path.Combine(dir, $"informe-{lang}.{ext}");
                var leaks = ReportService.ExportPrivate(Report(), path, known);
                Check(leaks.Count == 0 && File.Exists(path), $"{ext} ({lang}): se guarda sin fugas {string.Join(", ", leaks)}");
                if (!File.Exists(path)) continue;
                var raw = File.ReadAllText(path, ext == "pdf" ? Encoding.Latin1 : Encoding.UTF8);
                var text = PrivacyReport.ReadableText(path);
                var left = Secrets.Where(x => raw.Contains(x, StringComparison.OrdinalIgnoreCase) || text.Contains(x, StringComparison.OrdinalIgnoreCase)).ToList();
                Check(left.Count == 0, $"{ext} ({lang}): no queda ningún dato personal {string.Join(" | ", left)}");
                var mask = lang == "es" ? "oculto" : "hidden";
                Check(text.Contains(mask) && text.Contains("31.0.15.3623") || ext == "csv" && text.Contains("31.0.15.3623"), $"{ext} ({lang}): marca «{mask}» y conserva la versión del controlador");
                Check(text.Contains("SSD Prueba 1TB") && text.Contains("B550"), $"{ext} ({lang}): conserva los datos técnicos");
            }
            var open = Path.Combine(dir, $"completo-{lang}.json");
            ReportService.Export(Report(), open);
            Check(PrivacyReport.ReadableText(open).Contains("SERIE-DISCO-77812"), $"sin ocultar el informe sale completo ({lang})");
        }
        L.Init("es");

        // Un dato conocido que está en un texto fijo del informe no se puede ocultar: no se guarda nada.
        var blocked = Path.Combine(dir, "bloqueado.html");
        var found = ReportService.ExportPrivate(Report(), blocked, new[] { new SensitiveValue("Informe de diagnóstico", "nombre de usuario") });
        Check(found.Contains("nombre de usuario") && !File.Exists(blocked), "si queda un dato, no se guarda el archivo");
        File.WriteAllText(blocked, "anterior");
        ReportService.ExportPrivate(Report(), blocked, new[] { new SensitiveValue("Informe de diagnóstico", "nombre de usuario") });
        Eq(File.ReadAllText(blocked), "anterior", "y no pisa uno que ya estaba");
        Check(Directory.GetFiles(Path.GetTempPath(), "specs-informe-*").Length == 0, "no quedan archivos temporales");
        Directory.Delete(dir, true);
    }

    // ---------------------------------------------------------------- preferencias
    static byte[] Zip(params (string Name, byte[] Data)[] entries)
    {
        var m = new MemoryStream();
        using (var z = new ZipArchive(m, ZipArchiveMode.Create, true))
            foreach (var (n, d) in entries) { using var w = z.CreateEntry(n).Open(); w.Write(d); }
        return m.ToArray();
    }
    static byte[] Json(string s) => Encoding.UTF8.GetBytes(s);
    static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13 };

    static bool Rejected(byte[] file)
    {
        try { PreferencesPortability.Read(file); return false; }
        catch (InvalidDataException) { return true; }
    }

    static void Preferencias(string root)
    {
        // el Panel solo acepta sus bloques
        var dash = PreferencesPortability.Parse(System.Text.Encoding.UTF8.GetBytes("{\"DashboardOrder\":[\"disks\",\"inventado\",\"live\"],\"DashboardHidden\":[\"gpu\",\"otro\"]}"));
        Check(((List<string>)dash.Values["DashboardOrder"]!).SequenceEqual(new[] { "disks", "live" }) && ((List<string>)dash.Values["DashboardHidden"]!).SequenceEqual(new[] { "gpu" })
              && dash.Ignored == 2, "del Panel solo entran nombres de bloques conocidos");

        var names = typeof(AppSettings).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
            .Where(p => p.CanWrite).Select(p => p.Name).ToList();
        var loose = names.Where(n => !PreferencesPortability.Allowed.Contains(n) && !PreferencesPortability.Excluded.Contains(n)).ToList();
        Check(loose.Count == 0, $"todas las preferencias están clasificadas {string.Join(", ", loose)}");
        Check(!PreferencesPortability.Allowed.Intersect(PreferencesPortability.Excluded).Any(), "ninguna está en las dos listas");
        Check(PreferencesPortability.Allowed.All(names.Contains), "la lista blanca no nombra propiedades que no existen");

        // Lo que el programa guarda de fábrica y con cualquiera de sus opciones tiene que volver entero.
        var full = new AppSettings
        {
            Theme = "Negro 16-BIT", StartPage = "Monitor en vivo", Language = "pt", WidgetStyle = "Medidores", WidgetFont = "Press Start 2P",
            WidgetDiskSort = "Letra (A → Z)", WidgetExtra = "Nombre de la PC", WidgetLeft = 100, WidgetTop = double.NaN, AnimateSkins = null,
            CustomBg = "#FF101418", CleanScheduleTargets = { "Archivos temporales del usuario", "Caché de Google Chrome", "Caché de sombreadores (DirectX, NVIDIA, AMD)" },
            WidgetOrder = { "CPU", "Temp. CPU", "Núcleos CPU" }, WidgetColors = { ["Temp. GPU"] = "Verde" }, WidgetItemSizes = { ["CPU"] = 150 },
            Hotkeys = { ["fps"] = "Ctrl+Shift+F", ["widget"] = "", ["open"] = "Ctrl+Alt+Num1", ["clean"] = "Ctrl+Shift+L" },
            ExtraWidgets = { new WidgetConfig { Name = "Widget 2", WidgetItems = { "Zonas GPU" } } },
        };
        var file = new MemoryStream();
        PreferencesPortability.Write(file, full, "3.3.0", Png, ".png");
        var p = PreferencesPortability.Read(file.ToArray());
        Eq(p.Ignored, 0, "exportar e importar no pierde ningún valor");
        Eq(p.Version, "3.3.0", "versión");
        Eq(p.ImageExtension, ".png", "imagen");
        Check(!((Dictionary<string, string>)p.Values["Hotkeys"]!).ContainsKey("clean"), "el atajo que borra archivos no viaja");
        var target = new AppSettings { GameModeApps = { "miprograma" }, Hotkeys = { ["clean"] = "Ctrl+Alt+L" }, FinderFolder = "D:\\x" };
        PreferencesPortability.Apply(target, p);
        Eq(target.Theme, "Negro 16-BIT", "se aplica el tema");
        Eq(target.ExtraWidgets.Count, 1, "widgets adicionales");
        Eq(target.ExtraWidgets[0].WidgetItems.Count, full.ExtraWidgets[0].WidgetItems.Count, "los datos del widget adicional no se duplican");
        Eq(target.Hotkeys["clean"], "Ctrl+Alt+L", "los atajos locales que no viajan quedan");
        Eq(target.GameModeApps.Count, 1, "lo excluido no se toca");
        Eq(target.CleanScheduleTargets.Count, 3, "limpieza elegida");
        var scheduled = new AppSettings { CleanScheduleEnabled = true, CleanScheduleTargets = { "Papelera de reciclaje" } };
        PreferencesPortability.Apply(scheduled, p);
        Eq(scheduled.CleanScheduleTargets.Single(), "Papelera de reciclaje", "con la limpieza programada encendida no cambia qué se borra");

        // Nombres reales de temas, acentos y opciones: todos aceptados.
        var theme = File.ReadAllText(Path.Combine(root, "Services", "ThemeService.cs"));
        var themeNames = System.Text.RegularExpressions.Regex.Matches(theme, @"new(?: ThemePalette| AccentOption)?\(\s*""([^""#]+)""")
            .Select(m => m.Groups[1].Value).Where(n => !n.Contains("://")).Distinct().ToList();
        var bad = themeNames.Where(n => !PreferencesPortability.Parse(Json(JsonSerializer.Serialize(new { Theme = n }))).Values.ContainsKey("Theme")).ToList();
        Check(themeNames.Count > 30 && bad.Count == 0, $"los {themeNames.Count} nombres de temas y acentos se aceptan {string.Join(" | ", bad)}");

        // Archivo ajeno: nada excluido ni fuera de rango.
        var hostile = """
        {"Theme":"Medianoche","GameModeCloseApps":true,"GameModeApps":["explorer"],"CleanScheduleEnabled":true,"StartMinimized":false,
         "UpdateModeName":"Auto","RamAutoEnabled":true,"FinderFolder":"C:\\","CustomImage":"\\\\servidor\\x.png","Desconocida":1,
         "CustomBg":"ContextColor file://servidor/p.icc 1,0,0","WidgetFont":"file:///\\\\servidor\\f#X","UiFontOverride":"./x#Y",
         "StartPage":"..\\..\\x","Language":"fr","AlertCpuTempLimit":1e9,"AlertGpuTempLimit":"90","InterfaceOpacity":-5,"WidgetScale":99,
         "WidgetItems":["CPU",5,"http://x","RAM"],"Hotkeys":{"fps":"F","widget":"Shift+A","open":"Ctrl+O","clean":"Ctrl+L","ram":"Ctrl+R","power-cancel":"Ctrl+P","gamemode":"Ctrl+Alt+G"},
         "AlertsEnabled":"si","ExtraWidgets":[{"Name":"a","WidgetLeft":"Infinity","Malo":1},7,{},{},{},{},{},{},{},{},{}]}
        """;
        var (values, ignored) = PreferencesPortability.Parse(Json(hostile));
        Check(!values.Keys.Intersect(PreferencesPortability.Excluded).Any() && !values.ContainsKey("Desconocida"), "no entra nada excluido ni desconocido");
        Check(new[] { "CustomBg", "WidgetFont", "UiFontOverride", "StartPage", "Language", "AlertsEnabled", "AlertGpuTempLimit" }.All(k => !values.ContainsKey(k)), "rutas, direcciones y tipos equivocados se descartan");
        Eq((double)values["AlertCpuTempLimit"]!, 110, "número recortado al máximo");
        Eq((double)values["InterfaceOpacity"]!, 0.3, "número recortado al mínimo");
        Eq((double)values["WidgetScale"]!, 3, "escala recortada");
        Eq(string.Join(",", (List<string>)values["WidgetItems"]!), "CPU,RAM", "de una lista se toma lo válido");
        Eq(string.Join(",", ((Dictionary<string, string>)values["Hotkeys"]!).Keys), "open,gamemode", "solo atajos inofensivos y con Ctrl, Alt o Win");
        var extra = (List<WidgetConfig>)values["ExtraWidgets"]!;
        Check(extra.Count == 8 && double.IsNaN(extra[0].WidgetLeft), "como mucho 8 widgets y sin posiciones infinitas");
        Check(ignored > 10, $"se cuentan los ignorados ({ignored})");

        var ok = ("preferencias.json", Json("{\"Theme\":\"Medianoche\"}"));
        Check(!Rejected(Zip(ok)), "un zip mínimo se acepta");
        Check(Rejected(Json("no soy un zip")), "algo que no es zip");
        Check(Rejected(new byte[PreferencesPortability.MaxFileBytes + 1]), "archivo de más de 20 MB");
        Check(Rejected(Zip()), "zip vacío");
        Check(Rejected(Zip(("../preferencias.json", ok.Item2))), "nombre con ruta");
        Check(Rejected(Zip(ok, ("..\\fondo.png", Png))), "imagen con ruta");
        Check(Rejected(Zip(ok, ("programa.exe", Png))), "archivo inesperado");
        Check(Rejected(Zip(ok, ok)), "nombre repetido");
        Check(Rejected(Zip(ok, ("fondo.png", Json("MZ ejecutable")))), "imagen que no es imagen");
        Check(Rejected(Zip(ok, ("fondo.jpg", Png))), "imagen con otra extensión");
        Check(Rejected(Zip(ok, ("fondo.svg", Png))), "formato no admitido");
        Check(Rejected(Zip(("preferencias.json", new byte[PreferencesPortability.MaxJsonBytes + 1]))), "preferencias de más de 1 MB (bomba de compresión)");
        Check(Rejected(Zip(ok, ("fondo.png", Png.Concat(new byte[PreferencesPortability.MaxImageBytes]).ToArray()))), "imagen de más de 20 MB sin comprimir");
        Check(Rejected(Zip(("preferencias.json", Json("[1,2]")))), "JSON que no es un objeto");
        Check(Rejected(Zip(("preferencias.json", Json("{roto")))), "JSON roto");
        Check(Rejected(Zip(("preferencias.json", Json("{\"GameModeApps\":[]}")))), "nada importable");
        Check(Rejected(Zip(("preferencias.json", Json("{\"a\":" + new string('[', 100) + new string(']', 100) + "}")))), "JSON demasiado anidado");
        Eq(PreferencesPortability.Read(Zip(ok, ("version.txt", Json("<b>hola</b>")))).Version, "?", "versión inventada no se muestra");

        var screens = new List<(double, double, double, double)> { (0, 0, 1920, 1040), (1920, 0, 1280, 1000) };
        Eq(PreferencesPortability.Inside(2000, 100, screens), (2000d, 100d), "en el segundo monitor se queda");
        Eq(PreferencesPortability.Inside(5000, -900, screens), (1600d, 0d), "fuera de pantalla se trae adentro");
        Check(double.IsNaN(PreferencesPortability.Inside(double.NaN, double.NaN, screens).Left), "sin posición no cambia");
    }

    // ---------------------------------------------------------------- reporte en GitHub
    static void Enlace()
    {
        var body = IssueLink.Body(new[] { ("Qué pasó", "Se cerró\r\nal abrir & probar #1"), ("Qué esperaba", "  "), ("Datos", "3.3.0") });
        Eq(body, "### Qué pasó\nSe cerró\nal abrir & probar #1\n\n### Datos\n3.3.0", "texto del reporte");
        var (url, sent) = IssueLink.Build(IssueLink.Template("es"), IssueLink.Title("Se cerró\nsolo", "x"), body);
        Check(url.StartsWith("https://github.com/DjSonic01/SPECS-OPTIMUS/issues/new?template=falla.yml&title=Se%20cerr%C3%B3&body="), "dirección y codificación");
        Eq(sent, body, "si entra, no se recorta");
        Eq(Uri.UnescapeDataString(url[(url.IndexOf("&body=") + 6)..]), body, "lo que se manda es lo que se muestra");
        Eq(IssueLink.Template("pt"), "bug.yml", "formulario en inglés para los demás idiomas");
        Eq(IssueLink.Title("  ", "Problema"), "Problema", "título por omisión");
        Check(IssueLink.Title(new string('a', 300), "x").Length == 80, "título corto");
        foreach (var text in new[] { new string('ñ', 5000), string.Concat(Enumerable.Repeat("😀", 3000)), new string('a', 20000) })
        {
            var (u, b) = IssueLink.Build("bug.yml", "t", text);
            Check(u.Length <= IssueLink.MaxLength && u.Length > IssueLink.MaxLength - 20 && b.EndsWith('…') && !b.Contains('\uFFFD'), $"recorte a 6000 caracteres ({u.Length})");
        }
    }

    // ---------------------------------------------------------------- avisos
    static void Avisos()
    {
        var list = new List<Notice>();
        for (int i = 0; i < 60; i++) NoticeRules.Add(list, new Notice { Title = $"n{i}", Text = new string('x', 2000) });
        Eq(list.Count, 50, "se guardan los últimos 50");
        Eq(list[0].Title, "n59", "el más nuevo primero");
        Check(list[0].Text.Length == 1000, "texto recortado");
        Eq(NoticeRules.Read(NoticeRules.Write(list)).Count, 50, "escribir y leer");
        Eq(NoticeRules.Read("basura").Count, 0, "archivo dañado");
        Eq(NoticeRules.Read("[null,{\"Title\":null,\"Kind\":99}]").Single().Kind, NoticeKind.Info, "valores raros");
    }
}
