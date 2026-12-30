using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Specs.Core;

/// <summary>Qué tan seguro es que un resto pertenece al programa desinstalado.</summary>
public enum Confidence { Baja = 0, Media = 1, Alta = 2 }

/// <summary>
/// Reglas para reconocer restos de un programa desinstalado y, sobre todo, para no tocar nunca carpetas del sistema
/// o compartidas. Idea inspirada en el buscador de restos de Bulk Crap Uninstaller (niveles de confianza),
/// implementación propia. Sin acceso al disco: se puede probar.
/// </summary>
public static class LeftoverRules
{
    private static readonly Regex Parens = new(@"\([^)]*\)|\[[^\]]*\]", RegexOptions.Compiled);
    private static readonly Regex Version = new(@"\bv?\d+(\.\d+)+[a-z]?\b|\b(19|20)\d{2}\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex Noise = new(@"\b(x64|x86|64[- ]?bits?|32[- ]?bits?|version|versión|setup|installer|instalador|uninstall|edition|portable)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex NonAlnum = new(@"[^a-z0-9]+", RegexOptions.Compiled);

    /// <summary>Nombres de carpetas que comparten muchos programas: nunca se proponen enteras.</summary>
    private static readonly HashSet<string> Shared = new(StringComparer.OrdinalIgnoreCase)
    {
        "microsoft", "windows", "commonfiles", "microsoftshared", "windowsapps", "packages", "temp", "tmp", "programs", "installer",
        "packagecache", "intel", "nvidia", "nvidiacorporation", "amd", "ati", "realtek", "google", "mozilla", "adobe", "apple",
        "applecomputer", "oracle", "java", "python", "nodejs", "dotnet", "microsoftnet", "windowspowershell", "internetexplorer",
        "windowsdefender", "windowsmail", "windowsmediaplayer", "windowsnt", "windowsphotoviewer", "msbuild", "referenceassemblies",
        "steamapps", "common", "games", "juegos", "data", "cache", "logs", "config", "settings", "users", "public", "default",
        "documents", "downloads", "desktop", "pictures", "music", "videos", "appdata", "local", "locallow", "roaming", "programdata",
        "programfiles", "programfilesx86", "system32", "syswow64", "drivers", "fonts", "startmenu", "startup", "inicio", "crashdumps",
        "d3dscache", "nvidiacorporationsharedfiles", "comms", "connecteddevicesplatform", "virtualstore", "inetcache", "history",
        "classes", "policies", "wow6432node", "registeredapplications", "clients", "odbc", "khronos", "partner", "description",
        "software", "system", "currentversion", "uninstall", "run", "services", "specs", "specsoptimus",
    };

    /// <summary>Nombre normalizado: minúsculas, sin acentos, sin versiones ni palabras de relleno.</summary>
    public static string Normalize(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var t = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(t.Length);
        foreach (var ch in t)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
        t = Parens.Replace(sb.ToString().ToLowerInvariant(), " ");
        t = Version.Replace(t, " ");
        t = Noise.Replace(t, " ");
        t = NonAlnum.Replace(t, " ").Trim();
        return Regex.Replace(t, @"\s+", " ");
    }

    public static string Key(string? s) => Normalize(s).Replace(" ", "");

    public static bool IsShared(string folderName) => Shared.Contains(Key(folderName));

    /// <summary>¿El nombre de una carpeta o clave corresponde al programa? Devuelve null si no.</summary>
    public static Confidence? Match(string candidate, string programName, string? publisher = null)
    {
        string c = Key(candidate), p = Key(programName), pub = Key(publisher);
        if (c.Length < 4 || p.Length < 3 || Shared.Contains(c)) return null;
        if (c == p) return Confidence.Alta;
        // carpeta del fabricante (p. ej. «VideoLAN» para «VLC media player»): no es del programa en sí
        if (pub.Length > 0 && c == pub) return null;
        // «Mozilla Firefox» ↔ «Firefox»: el nombre sin el fabricante
        if (pub.Length > 0 && p.StartsWith(pub) && p.Length - pub.Length >= 4 && c == p[pub.Length..]) return Confidence.Alta;
        // (no se compara sólo la primera palabra: «Discord» no puede ser un resto de «Discord Bot Maker»)
        // uno empieza con el otro y comparten la mayor parte del nombre
        if (c.Length >= 6 && p.StartsWith(c) && c.Length >= p.Length * 0.6) return Confidence.Media;
        if (p.Length >= 6 && c.StartsWith(p) && p.Length >= c.Length * 0.6) return Confidence.Media;
        return null;
    }

    /// <summary>
    /// Rutas que nunca se borran: raíces de unidad, carpetas del sistema y del usuario, y cualquier carpeta que contenga
    /// a una de ellas. Recibe la lista de carpetas protegidas para poder probarlo sin Windows.
    /// </summary>
    public static bool IsProtected(string path, IEnumerable<string> protectedRoots)
    {
        if (string.IsNullOrWhiteSpace(path)) return true;
        string p;
        // fuera de Windows (pruebas) las rutas de Windows se comparan tal como vienen
        try { p = (OperatingSystem.IsWindows() ? Path.GetFullPath(path) : path).TrimEnd('\\', '/'); } catch { return true; }
        if (p.Length <= 3) return true;                                   // «C:» o «C:\»
        var segments = p.Split('\\', '/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length < 2) return true;
        foreach (var raw in protectedRoots)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var r = raw.TrimEnd('\\', '/');
            if (p.Equals(r, StringComparison.OrdinalIgnoreCase)) return true;                       // es la carpeta protegida
            if (r.StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase)) return true;           // la contiene
        }
        return IsShared(segments[^1]);
    }
}
