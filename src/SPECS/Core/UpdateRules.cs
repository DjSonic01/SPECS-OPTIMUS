using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Specs.Core;

/// <summary>Qué hace el programa con las versiones nuevas. De fábrica: solo avisar.</summary>
public enum UpdateMode { Off, Notify, Download, Auto }

/// <summary>Una versión publicada. Con AssetUrl vacío se anuncia, pero no se instala desde el programa.</summary>
public sealed record UpdateInfo(Version Version, string Tag, string Title, string Notes, string PageUrl, string AssetUrl, long Size, string Sha256);

/// <summary>Lo que se mira antes de instalar.</summary>
public sealed record GateState
{
    public bool SafeMode { get; init; }
    public bool WarningOpen { get; init; }
    /// <summary>Cuánto falta para el próximo apagado programado; null si no hay ninguno con hora.</summary>
    public TimeSpan? NextPlan { get; init; }
    public bool OtherProcess { get; init; }
    /// <summary>Tarea en curso que no conviene cortar, ya redactada; null si no hay.</summary>
    public string? Busy { get; init; }
    public bool KeepAwake { get; init; }
    /// <summary>Hay un apagado por condiciones: puede dispararse en cualquier momento.</summary>
    public bool ConditionalPlan { get; init; }
    /// <summary>Tiempo sin teclado ni mouse.</summary>
    public TimeSpan Idle { get; init; }
}

/// <summary>Lo que se mira para decidir si sale el aviso de versión nueva.</summary>
public sealed record NoticeState
{
    /// <summary>El modo ya resuelto con <see cref="UpdateRules.Effective"/>.</summary>
    public UpdateMode Mode { get; init; }
    /// <summary>Se puede instalar desde el programa (mientras no se sepa, se supone que sí).</summary>
    public bool CanInstall { get; init; } = true;
    public required Version Version { get; init; }
    public string Skipped { get; init; } = "";
    public DateTime RemindFrom { get; init; }
    public DateTime Now { get; init; }
    /// <summary>Versión cuya ventana ya se mostró en esta sesión ("" = ninguna).</summary>
    public string Shown { get; init; } = "";
    /// <summary>La ventana principal está en la bandeja o minimizada.</summary>
    public bool WindowHidden { get; init; }
    /// <summary>Hay algo que no conviene tapar: un programa a pantalla completa.</summary>
    public bool FullScreen { get; init; }
}

/// <summary>Qué hacer con el aviso: nada, esperar, avisar junto al reloj o mostrar la ventana.</summary>
public enum NoticeStep { None, Wait, Tray, Window }

/// <summary>Reglas de la actualización, sin red ni disco.</summary>
public static class UpdateRules
{
    /// <summary>Fijo a propósito: lo que se baja de acá se ejecuta como administrador.</summary>
    public const string Repo = "DjSonic01/SPECS-OPTIMUS";
    public const string RepoUrl = "https://github.com/" + Repo;
    public const string ReleasesUrl = RepoUrl + "/releases";
    private const string DownloadPrefix = ReleasesUrl + "/download/";

    public const long MinSize = 1L << 20, MaxSize = 400L << 20;
    private const int NotesLimit = 6000;

    public const string GateSafeMode = "En modo seguro no se puede actualizar.";
    public const string GateWarning = "Hay un aviso de apagado abierto.";
    public const string GatePlan = "Hay un apagado programado en menos de 10 minutos.";
    public const string GateProcess = "Hay otra copia de SPECS OPTIMUS abierta.";
    public const string GateAwake = "«Mantener despierto» está activo.";
    public const string GateCondition = "Hay un apagado por condiciones activo.";
    public const string GateInUse = "El equipo está en uso.";

    private static readonly Regex TagRx = new(@"\A[vV]?([0-9]{1,4}(?:\.[0-9]{1,4}){0,3})\z");
    private static readonly Regex AssetRx = new(@"\ASPECS-OPTIMUS-[0-9.]+-Instalador\.exe\z");
    private static readonly Regex DigestRx = new(@"\Asha256:([0-9a-fA-F]{64})\z");

    public static bool IsAssetName(string name) => AssetRx.IsMatch(name);

    /// <summary>
    /// Lee la respuesta de /releases/latest. null si es un borrador o una versión preliminar; FormatException si no se
    /// entiende. downloadPrefix solo cambia en las compilaciones de prueba.
    /// </summary>
    public static UpdateInfo? Parse(string json, string downloadPrefix = DownloadPrefix)
    {
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json); }
        catch (JsonException ex) { throw new FormatException("JSON", ex); }
        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) throw new FormatException("JSON");
            if (IsTrue(root, "draft") || IsTrue(root, "prerelease")) return null;
            string tag = Str(root, "tag_name");
            var m = TagRx.Match(tag);
            if (!m.Success) throw new FormatException("tag_name");
            var number = m.Groups[1].Value;
            var version = Version.Parse(Text(Version.Parse(number.Contains('.') ? number : number + ".0")));

            string title = Clean(Str(root, "name"), lines: false).Trim();
            if (title.Length == 0) title = tag;
            if (title.Length > 200) title = title[..200];

            string page = Str(root, "html_url");
            if (!IsUnder(page, RepoUrl + "/")) page = ReleasesUrl;

            string url = "", sha = "";
            long size = 0;
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                foreach (var a in assets.EnumerateArray())
                {
                    if (a.ValueKind != JsonValueKind.Object) continue;
                    var name = Str(a, "name");
                    if (!AssetRx.IsMatch(name)) continue;
                    var link = Str(a, "browser_download_url");
                    var digest = DigestRx.Match(Str(a, "digest"));
                    long length = a.TryGetProperty("size", out var s) && s.ValueKind == JsonValueKind.Number && s.TryGetInt64(out var n) ? n : 0;
                    if (IsUnder(link, downloadPrefix) && link.EndsWith("/" + name, StringComparison.Ordinal) && digest.Success && length is >= MinSize and <= MaxSize)
                        (url, sha, size) = (link, digest.Groups[1].Value.ToLowerInvariant(), length);
                    break;
                }
            return new UpdateInfo(version, tag, title, Str(root, "body"), page, url, size, sha);
        }
    }

    private static bool IsTrue(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
    private static string Str(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    /// <summary>
    /// La dirección empieza así y no tiene nada que la lleve a otro lado: ni «..», ni escapes, ni consulta.
    /// </summary>
    private static bool IsUnder(string url, string prefix)
        => url.StartsWith(prefix, StringComparison.Ordinal)
           && url.IndexOfAny(new[] { '%', '\\', '?', '#', '@' }) < 0
           && Uri.TryCreate(url, UriKind.Absolute, out var u) && u.AbsoluteUri == url;

    public static Version Normalize(Version v) => new(v.Major, Math.Max(0, v.Minor), Math.Max(0, v.Build), Math.Max(0, v.Revision));

    /// <summary>Solo se ofrece una versión posterior a la instalada.</summary>
    public static bool IsNewer(Version current, Version candidate) => Normalize(candidate) > Normalize(current);

    public static string Text(Version v) => Normalize(v) is var n && n.Revision > 0 ? n.ToString(4) : n.ToString(3);

    // ---------------- notas ----------------

    /// <summary>
    /// Notas en el idioma pedido (secciones «## Español», «## English», «## Português»); si falta, en inglés; si no, todo.
    /// Son texto ajeno: salen como texto simple, sin marcas ni caracteres de control, y recortadas.
    /// </summary>
    public static string NotesFor(string body, string lang)
    {
        if (body.Length > 40_000) body = body[..40_000];
        var lines = RemoveComments(Clean(body.Replace("\r\n", "\n"), lines: true)).Split('\n');
        string? Section(params string[] names)
        {
            int start = Array.FindIndex(lines, l => l.StartsWith("## ") && names.Contains(l[3..].Trim(), StringComparer.OrdinalIgnoreCase));
            if (start < 0) return null;
            int end = Array.FindIndex(lines, start + 1, l => l.StartsWith("## "));
            return string.Join("\n", lines[(start + 1)..(end < 0 ? lines.Length : end)]);
        }
        var names = lang switch { "en" => new[] { "English" }, "pt" => new[] { "Português", "Portugues" }, _ => new[] { "Español", "Espanol" } };
        var text = Plain(Section(names) ?? Section("English") ?? string.Join("\n", lines));
        return text.Length > NotesLimit ? text[..(NotesLimit - 1)] + "…" : text;
    }

    /// <summary>Sin caracteres de control ni los que invierten el sentido del texto.</summary>
    private static string Clean(string s, bool lines)
    {
        var b = new StringBuilder(s.Length);
        foreach (var c in s)
        {
            if (lines && c is '\n') b.Append(c);
            else if (c == '\t') b.Append(' ');
            else if (!char.IsControl(c) && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.Format) b.Append(c);
        }
        return b.ToString();
    }

    private static string RemoveComments(string s)
    {
        var b = new StringBuilder(s.Length);
        int at = 0;
        while (at < s.Length)
        {
            int open = s.IndexOf("<!--", at, StringComparison.Ordinal);
            if (open < 0) break;
            int close = s.IndexOf("-->", open + 4, StringComparison.Ordinal);
            if (close < 0) break;
            b.Append(s, at, open - at);
            at = close + 3;
        }
        return b.Append(s, at, s.Length - at).ToString();
    }

    private static string Plain(string s)
    {
        var lines = new List<string>();
        foreach (var raw in s.Split('\n'))
        {
            var line = raw.TrimEnd();
            var start = line.TrimStart();
            if (start.StartsWith("```")) continue;
            if (start.StartsWith('#')) line = start.TrimStart('#').TrimStart();
            else if (start.StartsWith('>')) line = start.TrimStart('>').TrimStart();
            else if (start.StartsWith("- ") || start.StartsWith("* ") || start.StartsWith("+ ")) line = line[..(line.Length - start.Length)] + "• " + start[2..];
            // Enlaces e imágenes: queda el texto. Los corchetes no se anidan, así que no hay vueltas atrás costosas.
            line = Regex.Replace(line, @"!?\[([^\[\]]*)\]\([^()\[\]]*\)", "$1");
            line = line.Replace("**", "").Replace("__", "").Replace("`", "");
            if (line.Length == 0 && (lines.Count == 0 || lines[^1].Length == 0)) continue;
            lines.Add(line);
        }
        return string.Join("\n", lines).TrimEnd();
    }

    // ---------------- cuándo ----------------

    /// <summary>El modo guardado; si no hay, sale de la casilla «Revisar una vez por día» de la 3.1.</summary>
    public static UpdateMode ModeFrom(string? saved, bool oldAutoCheck) => saved switch
    {
        nameof(UpdateMode.Off) => UpdateMode.Off,
        nameof(UpdateMode.Notify) => UpdateMode.Notify,
        nameof(UpdateMode.Download) => UpdateMode.Download,
        nameof(UpdateMode.Auto) => UpdateMode.Auto,
        _ => oldAutoCheck ? UpdateMode.Notify : UpdateMode.Off,
    };

    /// <summary>Primera consulta al rato de abrir; después el reloj mira cada media hora si toca.</summary>
    public static readonly TimeSpan FirstCheck = TimeSpan.FromSeconds(8), LookEvery = TimeSpan.FromMinutes(30);
    /// <summary>Entre consultas: con el programa abierto, y al abrirlo (para no insistir si se reinicia en cadena).</summary>
    public static readonly TimeSpan CheckEvery = TimeSpan.FromHours(6), CheckOnOpen = TimeSpan.FromMinutes(2);

    /// <summary>Al abrir, siempre; abierto, cada 6 horas. Una última consulta en el futuro es de un reloj mal puesto y no cuenta.</summary>
    public static bool ShouldCheck(UpdateMode mode, DateTime last, DateTime now, bool opening)
        => mode != UpdateMode.Off && (last > now || now - last >= (opening ? CheckOnOpen : CheckEvery));

    /// <summary>Si se avisa: ni la versión omitida, ni antes de que pase el «Más tarde» (nunca más de un día).</summary>
    public static bool ShouldOffer(UpdateInfo info, string skipped, DateTime remindFrom, DateTime now)
        => ShouldOffer(info.Version, skipped, remindFrom, now);

    public static bool ShouldOffer(Version version, string skipped, DateTime remindFrom, DateTime now)
    {
        if (Version.TryParse(skipped, out var s) && Normalize(s) == Normalize(version)) return false;
        return now >= remindFrom || remindFrom - now > TimeSpan.FromDays(1);
    }

    /// <summary>
    /// El aviso no sale con «No buscar», cuando se va a instalar solo, con la versión omitida o pospuesta, ni dos veces
    /// en la misma sesión. A pantalla completa se espera; con la ventana escondida se avisa junto al reloj.
    /// </summary>
    public static NoticeStep NoticeAction(NoticeState s)
    {
        if (s.Mode == UpdateMode.Off || (s.Mode == UpdateMode.Auto && s.CanInstall)) return NoticeStep.None;
        if (!ShouldOffer(s.Version, s.Skipped, s.RemindFrom, s.Now) || s.Shown == Text(s.Version)) return NoticeStep.None;
        if (s.FullScreen) return NoticeStep.Wait;
        return s.WindowHidden ? NoticeStep.Tray : NoticeStep.Window;
    }

    /// <summary>Las primeras líneas con texto de las notas, para el aviso.</summary>
    public static string FirstLines(string notes, int count)
    {
        var lines = notes.Split('\n').Where(l => l.Trim().Length > 0).ToList();
        var text = string.Join("\n", lines.Take(count));
        return lines.Count > count ? text + "\n…" : text;
    }

    /// <summary>
    /// Cómo se porta el modo automático con esta versión: si ya falló al instalarse, solo avisa; sin permisos de
    /// administrador Windows pediría permiso sin nadie delante, así que descarga y pregunta.
    /// </summary>
    public static UpdateMode Effective(UpdateMode mode, bool admin, Version version, string failed)
    {
        if (mode != UpdateMode.Auto) return mode;
        if (Version.TryParse(failed, out var f) && Normalize(f) == Normalize(version)) return UpdateMode.Notify;
        return admin ? UpdateMode.Auto : UpdateMode.Download;
    }

    /// <summary>Página de la versión publicada; las etiquetas son de tres números (v3.2.0).</summary>
    public static string TagPage(Version version) => $"{ReleasesUrl}/tag/v{Text(version)}";

    /// <summary>La ruta que devuelve GetFinalPathNameByHandle, sin el prefijo de rutas largas.</summary>
    public static string PlainPath(string path)
        => path.StartsWith(@"\\?\UNC\", StringComparison.Ordinal) ? @"\\" + path[8..]
            : path.StartsWith(@"\\?\", StringComparison.Ordinal) ? path[4..] : path;

    /// <summary>Por qué no se puede instalar ahora, o null. «Mantener despierto», un apagado por condiciones y el uso del equipo solo frenan al automático.</summary>
    public static string? Gate(GateState s, bool auto)
    {
        if (s.SafeMode) return GateSafeMode;
        if (s.WarningOpen) return GateWarning;
        if (s.NextPlan is { } next && next < TimeSpan.FromMinutes(10)) return GatePlan;
        if (s.OtherProcess) return GateProcess;
        if (s.Busy is not null) return s.Busy;
        if (auto && s.KeepAwake) return GateAwake;
        if (auto && s.ConditionalPlan) return GateCondition;
        if (auto && s.Idle < TimeSpan.FromMinutes(5)) return GateInUse;
        return null;
    }
}
