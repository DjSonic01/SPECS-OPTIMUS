using System.Text.RegularExpressions;
using Specs.Core;
namespace Specs.Core { public static class Log { public static string LogPath => System.IO.Path.Combine(System.IO.Path.GetTempPath(), "specs-traducciones", "specs.log"); public static void Warn(string m) => Console.WriteLine("WARN " + m); }
  public sealed class AppSettings { public string Language { get; set; } = ""; public long InstallerLanguageStamp { get; set; } public void Save() { } public static bool LoadFailed => false; } }
static class P {
  static int fails = 0;
  /// <summary>Busca la tabla de traducción subiendo desde la carpeta actual o la del ejecutable.</summary>
  static string Tsv() {
    foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
      for (var d = new DirectoryInfo(start); d is not null; d = d.Parent) {
        var f = Path.Combine(d.FullName, "src", "SPECS", "Assets", "Lang", "strings.tsv");
        if (File.Exists(f)) return f;
      }
    throw new FileNotFoundException("strings.tsv");
  }
  static void Eq(string got, string want, string what) { if (got != want) { fails++; Console.WriteLine($"FAIL {what}: «{got}» ≠ «{want}»"); } else Console.WriteLine($"OK   {what}: {got}"); }
  /// <summary>Cada línea de la tabla: tres columnas con texto, los mismos marcadores {0}, {1}… y sin claves repetidas.</summary>
  static void Table() {
    var marker = new Regex(@"(?<!\{)\{(\d+)[^{}]*\}");
    string Markers(string s) => string.Join(",", marker.Matches(s).Select(m => m.Groups[1].Value).Order());
    var seen = new HashSet<string>(StringComparer.Ordinal);
    int rows = 0, before = fails;
    var lines = File.ReadAllLines(Tsv());
    for (int i = 0; i < lines.Length; i++) {
      var line = lines[i];
      if (line.Length == 0 || line.StartsWith('#')) continue;
      rows++;
      var c = line.Split('\t');
      string at = $"línea {i + 1}: «{c[0]}»";
      void Bad(string why) { fails++; Console.WriteLine($"FAIL {why}, {at}"); }
      if (c.Length != 3 || c.Any(x => x.Trim().Length == 0)) { Bad("faltan o sobran columnas, o hay una vacía"); continue; }
      if (!seen.Add(c[0])) Bad("clave repetida");
      // las expresiones regulares escritas a mano (~^) no llevan marcadores en la clave
      if (!c[0].StartsWith("~^") && (Markers(c[1]) != Markers(c[0]) || Markers(c[2]) != Markers(c[0]))) Bad("marcadores distintos entre idiomas");
    }
    if (fails == before) Console.WriteLine($"OK   tabla: {rows} líneas con tres columnas, mismos marcadores y sin repetidas");
  }
  static void Main() {
    Directory.CreateDirectory("/tmp/loctest");
    L.Init("es"); Eq(L.T("Hora"), "Hora", "es identidad");
    L.Init("en");
    Eq(L.T("Hora"), "Time", "en Hora");
    Eq(L.T("Temp. CPU"), "CPU temp.", "en Temp. CPU");
    Eq(L.T("Caché de Google Chrome"), "Google Chrome cache", "en patrón caché");
    Eq(L.T("Disco C:"), "Disk C:", "en patrón disco");
    Eq(L.T("Disco duro raro"), "Disco duro raro", "en sin coincidencia");
    Eq(L.F("{0} de {1} programas arrancan con Windows.", 3, 10), "3 of 10 programs start with Windows.", "en formato");
    Eq(L.T("Estado: "), "Status: ", "en espacio final");
    Eq(L.T("   Salud"), "   Health", "en sangría");
    Eq(L.T("Navegador · Opera GX"), "Browser · Opera GX", "en patrón navegador");
    Eq(L.T("Instaladores de actualizaciones ya aplicadas (SoftwareDistribution\\Download)."), "Installers of updates already applied (SoftwareDistribution\\Download).", "en barra invertida");
    Eq(L.F("Se van a borrar {0} elementos:\n\n", 4), "4 items will be deleted:\n\n", "en salto de línea");
    Eq(L.T("Aportes de esta edición a SPECS — System Insight:\n\nTemperatura general"), "Contributions of this edition to SPECS — System Insight:\n\nOverall temperature", "en varias líneas");
    Eq(L.T("Zonas GPU"), "GPU zones", "en zonas");
    Eq(L.F("Más caliente: {0} ({1:0} °C)", L.T("Punto caliente"), 84.4), "Hottest: Hot spot (84 °C)", "en zona caliente");
    L.Init("pt");
    Eq(L.T("Hora"), "Hora", "pt Hora");
    Eq(L.T("Memoria de video\nBus PCIe"), "Memória de vídeo\nBarramento PCIe", "pt varias líneas");
    Eq(L.T("Configuración"), "Configurações", "pt Configuración");
    Eq(L.T("Cookies de Brave"), "Cookies do Brave", "pt patrón");
    Eq(L.F("Liberado {0} · {1:N0} en uso o protegidos", "2 GB", 5), "Liberado 2 GB · 5 em uso ou protegidos", "pt formato");
    // todas las traducciones con huecos se pueden formatear
    var rx = new Regex(@"\{(\d+)");
    foreach (var lang in new[] { "en", "pt" })
    {
      L.Init(lang);
      foreach (var line in File.ReadAllLines(Tsv()))
      {
        if (line.StartsWith("#") || line.Length == 0 || line.StartsWith("~")) continue;
        var key = line.Split('\t')[0].Replace("\\n", "\n").Replace("\\\\", "\\");
        int n = rx.Matches(key).Select(m => int.Parse(m.Groups[1].Value) + 1).DefaultIfEmpty(0).Max();
        if (n == 0) { if (L.T(key) == key && !key.StartsWith("SPECS") ) { } continue; }
        // entero: sirve para {0:0}, {0:N1} y también para {0:X2}, que no admite decimales
        var args = Enumerable.Range(0, n).Select(i => (object)1).ToArray();
        try { string.Format(L.T(key), args); } catch (Exception ex) { fails++; Console.WriteLine($"FAIL format {lang}: {key} → {ex.Message}"); }
        if (L.T(key) == key) { Console.WriteLine($"SIN TRADUCIR {lang}: {key}"); }
      }
    }
    Table();
    Console.WriteLine(fails == 0 ? "\nTODAS LAS PRUEBAS PASARON" : $"\n{fails} FALLAS");
  }
}
