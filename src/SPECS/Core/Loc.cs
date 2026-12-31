using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Specs.Core;

/// <summary>
/// Traducción de la interfaz (español, inglés y portugués).
/// El texto en español es la clave: el programa se escribe en español y, si el idioma elegido es otro,
/// cada texto se busca en la tabla Assets/Lang/strings.tsv (columnas: español, inglés, portugués).
/// Lo que no está en la tabla se muestra en español, nunca vacío.
/// </summary>
public static partial class L
{
    /// <summary>Códigos de idioma disponibles y su nombre en ese mismo idioma.</summary>
    public static readonly (string Code, string Name)[] Languages = { ("es", "Español"), ("en", "English"), ("pt", "Português (Brasil)") };

    public static string Lang { get; private set; } = "es";
    public static bool IsSpanish => Lang == "es";

    /// <summary>Cultura para nombres de días y meses (los números siguen la configuración regional de Windows).</summary>
    public static CultureInfo Culture { get; private set; } = new("es-ES");

    private static readonly Dictionary<string, string> Map = new(StringComparer.Ordinal);
    private static readonly List<(Regex Re, string Format)> Patterns = new();
    private static readonly HashSet<string> Missing = new(StringComparer.Ordinal);
    private static readonly object MissingLock = new();

    /// <summary>Idioma de Windows: español, portugués o inglés; cualquier otro idioma usa inglés.</summary>
    public static string SystemLanguage()
    {
        string two = CultureInfo.InstalledUICulture.TwoLetterISOLanguageName;
        try { two = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName; } catch { /* queda el idioma de instalación de Windows */ }
        return two is "es" or "pt" or "en" ? two : "en";
    }

    public static bool IsValid(string? code) => code is "es" or "en" or "pt";

    /// <summary>
    /// Decide el idioma al arrancar: si el instalador dejó una elección nueva (idioma.txt junto al programa) se adopta;
    /// si no, el guardado en la configuración; si no hay ninguno, el de Windows.
    /// </summary>
    public static string Resolve(AppSettings s)
    {
        try
        {
            string f = Path.Combine(AppContext.BaseDirectory, "idioma.txt");
            // El idioma del instalador se adopta una sola vez por instalación (cuando cambia el archivo). Si las
            // preferencias no se pudieron leer, no se toca nada: guardar ahora pisaría las del usuario.
            if (!AppSettings.LoadFailed && File.Exists(f))
            {
                long stamp = File.GetLastWriteTimeUtc(f).Ticks;
                if (stamp != s.InstallerLanguageStamp)
                {
                    string code = File.ReadAllText(f).Trim().ToLowerInvariant();
                    if (IsValid(code)) s.Language = code;
                    s.InstallerLanguageStamp = stamp;
                    s.Save();
                }
            }
        }
        catch (Exception ex) { Log.Warn($"Installer language: {ex.GetType().Name}"); }
        return IsValid(s.Language) ? s.Language : SystemLanguage();
    }

    public static void Init(string code)
    {
        Lang = IsValid(code) ? code : "es";
        Culture = Lang switch { "en" => new CultureInfo("en-US"), "pt" => new CultureInfo("pt-BR"), _ => new CultureInfo("es-ES") };
        Map.Clear(); Patterns.Clear();
        if (Lang == "es") return;
        int col = Lang == "en" ? 1 : 2;
        try
        {
            using var st = typeof(L).Assembly.GetManifestResourceStream("Specs.Assets.Lang.strings.tsv");
            if (st is null) return;
            using var rd = new StreamReader(st, Encoding.UTF8);
            string? line;
            while ((line = rd.ReadLine()) is not null)
            {
                if (line.Length == 0 || line[0] == '#') continue;
                var parts = line.Split('\t');
                if (parts.Length <= col) continue;
                string key = Unescape(parts[0]), val = Unescape(parts[col]);
                if (key.Length == 0 || val.Length == 0) continue;
                if (key[0] == '~')   // patrón: «Caché de {0}» traduce «Caché de Chrome»
                {
                    var rx = key.StartsWith("~^") ? key[1..]   // «~^…» = expresión regular escrita a mano
                           : "^" + Regex.Escape(key[1..]).Replace(@"\{0}", "(.+?)").Replace(@"\{1}", "(.+?)") + "$";
                    Patterns.Add((new Regex(rx, RegexOptions.Compiled | RegexOptions.CultureInvariant), val));
                }
                else Map[key] = val;
            }
        }
        catch (Exception ex) { Log.Warn($"No se pudo cargar la traducción: {ex.Message}"); }
    }

    private static string Unescape(string s) => s.Contains('\\') ? s.Replace("\\n", "\n").Replace("\\t", "\t").Replace("\\\\", "\\") : s;

    /// <summary>Traduce un texto en español al idioma elegido (si no está en la tabla, lo deja igual).</summary>
    public static string T(string? es)
    {
        if (string.IsNullOrEmpty(es)) return es ?? "";
        if (Lang == "es") return es;
        if (Map.TryGetValue(es, out var t)) return t;
        // texto de varias líneas armado con líneas conocidas (créditos, aportes): se traduce línea por línea
        if (es.IndexOf('\n') >= 0) return string.Join("\n", es.Split('\n').Select(T));
        foreach (var (re, fmt) in Patterns)
        {
            var m = re.Match(es);
            if (m.Success) return string.Format(fmt, m.Groups.Cast<Group>().Skip(1).Select(g => (object)T(g.Value)).ToArray());
        }
        Note(es);
        return es;
    }

    /// <summary>Formatea un texto con datos: L.F("Quedan {0} libres", espacio).</summary>
    public static string F(string es, params object?[] args)
    {
        try { return string.Format(CultureInfo.CurrentCulture, T(es), args); }
        catch (FormatException) { return string.Format(CultureInfo.CurrentCulture, es, args); }   // traducción mal armada: se usa el original
    }

    /// <summary>Anota los textos en español que faltan traducir (logs\traducciones-faltantes-xx.txt).</summary>
    private static void Note(string es)
    {
        if (es.Length > 400 || !LooksSpanish(es)) return;
        lock (MissingLock)
        {
            if (!Missing.Add(es) || Missing.Count > 2000) return;
            try
            {
                string dir = Path.GetDirectoryName(Log.LogPath) ?? "";
                if (dir.Length > 0) File.AppendAllText(Path.Combine(dir, $"traducciones-faltantes-{Lang}.txt"), es.Replace("\n", "\\n") + Environment.NewLine);
            }
            catch { /* la lista de textos sin traducir es solo una ayuda para quien desarrolla */ }
        }
    }

    // Sólo se anotan textos que parecen español (tilde/ñ o al menos dos palabras típicas), no datos ni textos ya traducidos.
    private static readonly Regex SpanishMark = new(@"[áéíóúñ¿¡]", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex SpanishWord = new(@"\b(de|del|la|las|los|el|con|para|por|sin|que|una|se|y)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static bool LooksSpanish(string s) => SpanishMark.IsMatch(s) || SpanishWord.Matches(s).Count >= 2;
}
