using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace Specs.Core;

/// <summary>Un dato de este equipo que no tiene que salir. <paramref name="Kind"/> dice qué es, para avisar.</summary>
public sealed record SensitiveValue(string Value, string Kind, bool WholeWord = false);

/// <summary>Qué se considera dato personal y cómo se lo reconoce.</summary>
public static partial class PrivacyRules
{
    /// <summary>Cuentas y nombres de fábrica: no identifican a nadie y aparecen en los textos del informe.</summary>
    private static readonly HashSet<string> Generic = new(StringComparer.OrdinalIgnoreCase)
    {
        "admin", "administrador", "administrator", "user", "usuario", "usuário", "owner", "propietario", "home", "default",
        "defaultuser0", "invitado", "guest", "convidado", "windows", "microsoft", "workgroup", "local", "localdomain",
        "desktop", "laptop", "notebook", "equipo",
        // partes de un nombre completo que son palabras corrientes
        "del", "los", "las", "san", "von", "van", "the",
    };

    /// <summary>Lo que traen de fábrica los campos sin completar.</summary>
    private static readonly HashSet<string> Placeholders = new(StringComparer.OrdinalIgnoreCase)
    {
        "to be filled by o.e.m.", "default string", "none", "n/a", "unknown", "desconocido", "system serial number",
        "system product name", "not applicable", "not specified", "not available", "o.e.m.", "oem", "serialnumber", "0.0.0.0",
    };

    public static bool IsUsable(string? value)
    {
        var v = value?.Trim() ?? "";
        return v.Length >= 3 && v != "—" && !Generic.Contains(v) && !Placeholders.Contains(v)
               && v.Distinct().Count() > 1;   // «0000», «FFFF»…
    }

    /// <summary>Campos del informe cuyo valor entero es personal. El segundo dato dice si además se lo busca en el resto.</summary>
    public static readonly Dictionary<string, (string Kind, bool Harvest)> Fields = new(StringComparer.Ordinal)
    {
        ["Número de serie"] = ("número de serie", true),
        ["Dirección MAC"] = ("dirección MAC", true),
        ["IPv4"] = ("dirección IP", true),
        ["IPv6"] = ("dirección IP", true),
        ["Puerta de enlace"] = ("dirección IP", true),
        ["DNS"] = ("dirección IP", true),
        ["Servidor DHCP"] = ("dirección IP", true),
        ["SSID Wi-Fi"] = ("nombre de la red Wi-Fi", true),
        ["Nombre del equipo"] = ("nombre del equipo", true),
        ["Usuario registrado"] = ("nombre de usuario", true),
        ["ID del procesador"] = ("identificador del procesador", true),
        // proveedor y servidor cercano de la prueba de velocidad: dicen desde dónde se conecta
        ["Proveedor"] = ("proveedor de internet", false),
        ["Servidor (Cloudflare)"] = ("servidor cercano", false),
    };

    /// <summary>Nombres de adaptador que pone Windows: cualquier otro lo escribió alguien.</summary>
    public static bool IsStandardAdapterName(string name) => StandardAdapter().IsMatch(name.Trim());

    [GeneratedRegex(@"^(Ethernet|Wi-?Fi|Conexión de área local|Local Area Connection|Conexão Local|Bluetooth Network Connection|Conexión de red Bluetooth|Conexão de Rede Bluetooth|Conexión de red inalámbrica|Wireless Network Connection|vEthernet \((Default Switch|WSL[^)]*)\))\*?( \d+)?\*?( \d+)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex StandardAdapter();
}

/// <summary>Reemplaza los datos personales y después revisa que no haya quedado ninguno.</summary>
public sealed partial class Scrubber
{
    private readonly List<(Regex Re, string Kind)> _known = new();
    private readonly HashSet<string> _seen = new(StringComparer.OrdinalIgnoreCase);
    private bool _sorted = true;

    public Scrubber(IEnumerable<SensitiveValue> known, string mask = "oculto")
    {
        Mask = mask;
        foreach (var k in known) Add(k);
    }

    public string Mask { get; }

    public void Add(SensitiveValue k)
    {
        var v = k.Value?.Trim() ?? "";
        if (!PrivacyRules.IsUsable(v) || v.Equals(Mask, StringComparison.OrdinalIgnoreCase) || !_seen.Add(v)) return;
        var pattern = Regex.Escape(v).Replace(@"\ ", @"\s+");
        // Los cortos y las partes de un nombre solo como palabra suelta: «Ana» no es parte de «Semana».
        if (k.WholeWord || v.Length < 6) pattern = @"(?<![\p{L}\p{N}])" + pattern + @"(?![\p{L}\p{N}])";
        _known.Add((new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), k.Kind));
        _sorted = false;
        // una MAC también aparece sin separadores o con guiones
        if (v.Length == 17 && Mac().IsMatch(v))
            foreach (var separator in new[] { "", "-", ":" }) Add(k with { Value = string.Join(separator, v.Split(':', '-')) });
    }

    /// <summary>Los más largos primero: así una ruta se reemplaza entera y no solo el nombre que lleva dentro.</summary>
    private List<(Regex Re, string Kind)> Known
    {
        get
        {
            if (!_sorted) { _known.Sort((a, b) => b.Re.ToString().Length.CompareTo(a.Re.ToString().Length)); _sorted = true; }
            return _known;
        }
    }

    /// <summary>El texto sin datos conocidos ni nada con forma de dato personal.</summary>
    /// <param name="versions">El campo es una versión: cuatro números con puntos no son una dirección IP.</param>
    public string Text(string? text, bool versions = false)
    {
        if (string.IsNullOrEmpty(text)) return text ?? "";
        var s = text;
        s = UserPath().Replace(s, m => m.Groups[1].Value + Mask);
        foreach (var (re, _) in Known) s = re.Replace(s, _ => Mask);
        s = Serial().Replace(s, m => m.Groups[1].Value + Mask);
        s = Unc().Replace(s, _ => Mask);
        s = Email().Replace(s, _ => Mask);
        s = Sid().Replace(s, _ => Mask);
        s = Guid_().Replace(s, _ => Mask);
        s = ProductKey().Replace(s, _ => Mask);
        s = Mac().Replace(s, _ => Mask);
        s = Ipv6().Replace(s, m => IsIpv6(m.Value) ? Mask : m.Value);
        if (!versions) s = Ipv4().Replace(s, m => VersionBefore().IsMatch(s.AsSpan(0, m.Index)) ? m.Value : Mask);
        return s;
    }

    /// <summary>El valor de un campo del informe.</summary>
    public string Field(string name, string value)
    {
        if (PrivacyRules.Fields.ContainsKey(name) && value is not ("" or "—")) return Mask;
        return Text(value, IsVersionField(name));
    }

    public static bool IsVersionField(string name)
        => new[] { "ersión", "ersion", "ersão", "Firmware", "ontrolador", "river", "BIOS" }.Any(p => name.Contains(p, StringComparison.Ordinal));

    /// <summary>Clases de datos que siguen en el texto (lista vacía = no quedó ninguno).</summary>
    public List<string> Leaks(string text)
    {
        // El nombre del programa puede coincidir con el de un equipo y no es un dato de nadie.
        text = text.Replace("SPECS OPTIMUS", " ", StringComparison.Ordinal);
        var found = Known.Where(k => k.Re.IsMatch(text)).Select(k => k.Kind).ToList();
        if (Mac().IsMatch(text)) found.Add("dirección MAC");
        if (Email().IsMatch(text)) found.Add("correo");
        if (Sid().IsMatch(text)) found.Add("identificador de usuario");
        if (UserPath().Matches(text).Any(m => !m.Groups[2].Value.StartsWith(Mask, StringComparison.Ordinal))) found.Add("carpeta de usuario");
        return found.Distinct().ToList();
    }

    private static bool IsIpv6(string s)
        => s.Length >= 4 && IPAddress.TryParse(s, out var a) && a.AddressFamily == AddressFamily.InterNetworkV6;

    [GeneratedRegex(@"((?<![\p{L}])[a-z]:[\\/]+(?:users|usuarios|documents and settings)[\\/]+)([^\\/:*?""<>|\r\n]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UserPath();
    [GeneratedRegex(@"(N/S )(?!oculto|hidden|\))[^)\r\n]+", RegexOptions.CultureInvariant)]
    private static partial Regex Serial();
    [GeneratedRegex(@"(?<![\\\w:])\\\\[\w$-][\w.$-]*(\\[^\\\s""<>|]+)*", RegexOptions.CultureInvariant)]
    private static partial Regex Unc();
    [GeneratedRegex(@"[\w.+-]+@[\w-]+(\.[\w-]+)+")]
    private static partial Regex Email();
    [GeneratedRegex(@"\bS-1-\d+(-\d+){2,}", RegexOptions.IgnoreCase)]
    private static partial Regex Sid();
    [GeneratedRegex(@"\b[0-9a-f]{8}-([0-9a-f]{4}-){3}[0-9a-f]{12}\b", RegexOptions.IgnoreCase)]
    private static partial Regex Guid_();
    [GeneratedRegex(@"\b([A-Z0-9]{5}-){4}[A-Z0-9]{5}\b")]
    private static partial Regex ProductKey();
    [GeneratedRegex(@"(?<![0-9a-f:-])([0-9a-f]{2}[:-]){5}[0-9a-f]{2}(?![0-9a-f:-])", RegexOptions.IgnoreCase)]
    private static partial Regex Mac();
    [GeneratedRegex(@"(?<![\w:.])[0-9a-fA-F]{0,4}(:[0-9a-fA-F]{0,4}){2,7}(%\w+)?(?![\w:])")]
    private static partial Regex Ipv6();
    [GeneratedRegex(@"(?<![\d.])((25[0-5]|2[0-4]\d|1?\d?\d)\.){3}(25[0-5]|2[0-4]\d|1?\d?\d)(?!\.?\d)")]
    private static partial Regex Ipv4();
    [GeneratedRegex(@"(versi[oó]n|versão|version|controlador|driver|firmware|bios)\s*:?\s*v?$|\bv$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex VersionBefore();
}
