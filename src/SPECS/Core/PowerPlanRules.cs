using System.Text.RegularExpressions;

namespace Specs.Core;

/// <summary>Qué hacer con el plan de energía que quedó guardado por el modo juego. Sin Windows: se puede probar.</summary>
public static partial class PowerPlanRules
{
    public static readonly Guid Balanced = new("381b4222-f694-41f0-9685-ff5bb260df2e");

    [GeneratedRegex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")]
    private static partial Regex GuidPattern();

    public static List<Guid> Schemes(string? powercfgList)
        => GuidPattern().Matches(powercfgList ?? "").Select(m => Guid.Parse(m.Value)).ToList();

    /// <summary>
    /// Plan que hay que activar para deshacer el modo juego. Null si no hay nada guardado o si no se pudo leer la
    /// lista de planes (se deja guardado para otra vez). Si el plan guardado ya no existe, Equilibrado.
    /// </summary>
    public static (Guid? scheme, bool fallback) SchemeToRestore(string? saved, string? powercfgList)
    {
        if (!Guid.TryParse(saved, out var g)) return (null, false);
        var list = Schemes(powercfgList);
        if (list.Count == 0) return (null, false);
        return list.Contains(g) ? (g, false) : (Balanced, true);
    }

    /// <summary>Lo que se guarda antes de cambiar: si ya había algo sin restaurar, eso es lo original.</summary>
    public static string Remember(string? saved, Guid current) => Guid.TryParse(saved, out _) ? saved! : current.ToString();
}
