namespace Specs.Core;

/// <summary>Carpetas del equipo que una limpieza de temporales nunca puede alcanzar.</summary>
public sealed record TempKnown(string Windows, string Profile, string Desktop, string Documents, string Downloads,
    string ProgramFiles, string ProgramFilesX86, string ProgramData, string LocalAppData);

/// <summary>
/// Reglas de lo que se puede borrar. Ante la duda, la respuesta es no. Sin acceso al disco: se puede probar.
/// Las rutas son siempre de Windows, también cuando las pruebas corren en otro sistema.
/// </summary>
public static class CleanRules
{
    /// <summary>Ruta local absoluta partida en segmentos («C:», «Users», …), con «.» y «..» resueltos; null si no lo es.</summary>
    private static List<string>? Segments(string? path)
    {
        var p = (path ?? "").Trim().Trim('"').Replace('/', '\\');
        if (p.Length < 3 || !char.IsAsciiLetter(p[0]) || p[1] != ':' || p[2] != '\\') return null;   // relativa o de red
        var list = new List<string> { p[..2] };
        foreach (var raw in p[3..].Split('\\', StringSplitOptions.RemoveEmptyEntries))
        {
            if (raw == ".") continue;
            if (raw == "..") { if (list.Count > 1) list.RemoveAt(list.Count - 1); continue; }
            var seg = raw.TrimEnd(' ', '.');   // Windows ignora espacios y puntos finales
            if (seg.Length == 0 || seg.IndexOfAny(new[] { '*', '?', ':' }) >= 0) return null;
            list.Add(seg);
        }
        return list;
    }

    private static string? Normal(string? path) => Segments(path) is { } s ? string.Join('\\', s) : null;

    private static bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
    private static bool Under(string path, string root) => path.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase);

    /// <summary>null si la carpeta temporal se puede limpiar; si no, el motivo (para el registro).</summary>
    public static string? TempProblem(string? path, TempKnown known)
    {
        if (Segments(path) is not { } seg) return "no es una ruta local completa";
        if (seg.Count < 2) return "es la raíz de una unidad";
        string p = string.Join('\\', seg);
        foreach (var folder in new[] { known.Windows, known.Profile, known.Desktop, known.Documents, known.Downloads,
                                       known.ProgramFiles, known.ProgramFilesX86, known.ProgramData })
            if (Normal(folder) is { } k && (Same(p, k) || Under(k, p)))
                return $"es o contiene {k}";
        if (Normal(known.LocalAppData) is { } local && Same(p, local + @"\Temp")) return null;
        static bool IsTemp(string s) => Same(s, "temp") || Same(s, "tmp");
        if (IsTemp(seg[^1]) || (seg.Count > 2 && IsTemp(seg[^2]))) return null;
        return "no parece una carpeta temporal";
    }

    /// <summary>
    /// true si una carpeta de caché es en verdad un enlace que lleva a Windows, a los programas o a las carpetas del
    /// usuario. Una caché mudada a otra unidad es válida, y una que ya está en la red, también.
    /// </summary>
    public static bool LeadsElsewhere(string dir, string real, TempKnown known)
    {
        if (Same(dir.Replace('/', '\\').TrimEnd('\\'), real.TrimEnd('\\'))) return false;
        if (Normal(dir) is not { } d || Normal(real) is not { } r) return true;
        if (Same(d, r)) return false;
        if (r.Length < 4) return true;   // la raíz de una unidad
        foreach (var folder in new[] { known.Windows, known.ProgramFiles, known.ProgramFilesX86, known.ProgramData, known.Desktop, known.Documents, known.Downloads })
            if (Normal(folder) is { } k && (Same(r, k) || Under(k, r) || (Under(r, k) && !Under(d, k)))) return true;
        if (Normal(known.Profile) is not { } p) return false;
        // Imágenes, Música, AppData\Roaming…: dentro del perfil, las cachés solo pueden estar en AppData\Local
        return Same(r, p) || Under(p, r) || (Under(r, p) && !(Normal(known.LocalAppData) is { } local && Under(r, local)));
    }

    /// <summary>Carpetas de primer nivel que son de Windows o de programas en cualquier unidad.</summary>
    private static readonly string[] SystemTop =
        { "Windows", "Program Files", "Program Files (x86)", "ProgramData", "$Recycle.Bin", "System Volume Information", "Recovery", "Windows.old", "$WinREAgent" };

    /// <summary>
    /// true si el archivo está en una carpeta donde un duplicado puede ser necesario para que algo funcione:
    /// Windows, programas instalados, datos de programas o cualquiera de <paramref name="roots"/>.
    /// </summary>
    public static bool IsSensitive(string path, IEnumerable<string> roots)
    {
        if (Segments(path) is not { } seg) return true;
        if (seg.Count > 2 && SystemTop.Contains(seg[1], StringComparer.OrdinalIgnoreCase)) return true;
        if (seg.Skip(1).Take(seg.Count - 2).Contains("AppData", StringComparer.OrdinalIgnoreCase)) return true;   // de cualquier usuario
        string p = string.Join('\\', seg);
        foreach (var root in roots)
            if (Normal(root) is { } r && r.Length > 2 && (Same(p, r) || Under(p, r)))
                return true;
        return false;
    }

    /// <summary>Capacidad (MB) que se supone cuando Windows no la informa: el 3 % de la unidad, menos de lo que reserva de fábrica.</summary>
    public static long UnknownBinMb(long driveBytes) => Math.Max(0, driveBytes) / 100 * 3 / (1024 * 1024);

    /// <summary>
    /// ¿Entra en la Papelera? <paramref name="maxMb"/> es la capacidad configurada para la unidad (null si no se
    /// sabe) y <paramref name="noBin"/> que la unidad no tiene Papelera o está configurada para borrar directo.
    /// </summary>
    public static bool FitsRecycleBin(long size, long? maxMb, bool noBin)
        => !noBin && (maxMb is not { } mb || size <= mb * 1024L * 1024L);
}
