using System.Text.RegularExpressions;

namespace Specs.Core;

/// <summary>Ejecuta bcdedit. La implementación real está en los servicios.</summary>
public interface IBcd { (int Code, string Output) Run(string args); }

/// <summary>Modo seguro de una sola vez: entrada de arranque aparte y bootsequence. La entrada normal no se toca.</summary>
public sealed class SafeBoot(IBcd bcd, string backupPath)
{
    private const string Description = "SPECS OPTIMUS - Modo seguro";
    private const string GuidPattern = @"\{[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}\}";

    /// <summary>
    /// Deja armado el próximo arranque en modo seguro. Ante cualquier falla deshace lo hecho.
    /// Si Ok es false y Guid no está vacío, no se pudo deshacer: hay que reintentar Disarm(Guid).
    /// </summary>
    public (bool Ok, string Guid, string Error) Arm(bool network, Func<string, bool>? beforeSequence = null)
    {
        var current = Run("/enum {current}");
        if (current.Code != 0) return (false, "", "No se pudo leer la configuración de arranque.");
        if (HasSafeBoot(current.Output)) return (false, "", "Windows ya está configurado para arrancar siempre en modo seguro.");
        if (Run($"/export \"{backupPath}\"").Code != 0) return (false, "", "No se pudo hacer la copia de respaldo del arranque.");

        var copy = Run($"/copy {{current}} /d \"{Description}\"");
        var guid = copy.Code == 0 ? ParseGuid(copy.Output) : null;
        if (guid is null) return (false, "", "No se pudo crear la entrada de arranque para el modo seguro.");

        if (Run($"/set {guid} safeboot {(network ? "network" : "minimal")}").Code == 0
            && Run($"/displayorder {guid} /remove").Code == 0
            && (beforeSequence?.Invoke(guid) ?? true)   // la limpieza queda lista antes de que el arranque cambie
            && Run($"/bootsequence {guid}").Code == 0)
            return (true, guid, "");

        return Disarm(guid)
            ? (false, "", "No se pudo preparar el modo seguro. El arranque quedó como estaba.")
            : (false, guid, "No se pudo preparar el modo seguro ni deshacer del todo los cambios.");
    }

    /// <summary>Borra la secuencia y la entrada. Se puede repetir. True si no quedó rastro comprobado.</summary>
    public bool Disarm(string guid)
    {
        Run("/deletevalue {bootmgr} bootsequence"); // código 1 si no había secuencia
        if (!Regex.IsMatch(guid ?? "", "^" + GuidPattern + @"\z")) return false;
        Run($"/delete {guid}");
        // /v muestra los identificadores completos, también el de la entrada en uso.
        var all = Run("/enum all /v");
        return all.Code == 0 && !all.Output.Contains(guid!, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Borra las entradas propias que quedaron sin marca (se reconocen por la descripción exacta). Nunca la entrada en
    /// uso ni la predeterminada; si no se sabe cuáles son, no borra nada.
    /// </summary>
    public void RemoveOrphans()
    {
        var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var which in new[] { "{current}", "{default}" })
        {
            var r = Run($"/enum {which} /v");
            if (r.Code != 0 || EntryId(r.Output) is not { } id) return;
            keep.Add(id);
        }
        var all = Run("/enum all /v");
        if (all.Code != 0) return;
        foreach (var block in Regex.Split(all.Output, @"\r?\n[ \t]*\r?\n"))
            if (Regex.IsMatch(block, $@"^description[ \t]+{Regex.Escape(Description)}[ \t]*\r?$", RegexOptions.Multiline)
                && EntryId(block) is { } guid && !keep.Contains(guid))
                Run($"/delete {guid}");
    }

    // El nombre «identificador» se traduce: es el primer renglón después de los guiones.
    private static string? EntryId(string block)
        => Regex.Match(block, @"-{3,}[ \t]*\r?\n\S+[ \t]+(" + GuidPattern + @")[ \t]*(\r?\n|$)") is { Success: true } m ? m.Groups[1].Value : null;

    /// <summary>La entrada actual arranca siempre en modo seguro (por ejemplo, desde msconfig).</summary>
    public bool IsPermanent()
    {
        var r = Run("/enum {current}");
        return r.Code == 0 && HasSafeBoot(r.Output);
    }

    public bool ClearPermanent()
    {
        if (Run("/deletevalue {current} safeboot").Code == 0) return true;
        var r = Run("/enum {current}");
        return r.Code == 0 && !HasSafeBoot(r.Output);
    }

    public static string? ParseGuid(string output) => Regex.Match(output ?? "", GuidPattern) is { Success: true } m ? m.Value : null;

    // Los nombres de los elementos no se traducen, a diferencia del resto de la salida.
    private static bool HasSafeBoot(string output) => Regex.IsMatch(output, @"^\s*safeboot\s", RegexOptions.Multiline | RegexOptions.IgnoreCase);

    private (int Code, string Output) Run(string args)
    {
        try { return bcd.Run(args); }
        catch (Exception ex) { return (-1, ex.Message); }
    }
}
