namespace Specs.Core;

/// <summary>Reglas del menú lateral: qué secciones se pliegan y por dónde pasan las flechas.</summary>
public static class NavRules
{
    /// <summary>Las secciones del menú; lo guardado solo puede nombrar estas.</summary>
    public static readonly string[] Groups = { "GENERAL", "HARDWARE", "SISTEMA", "HERRAMIENTAS" };

    /// <summary>Lo guardado, sin nombres desconocidos ni repetidos y en el orden del menú.</summary>
    public static List<string> Clean(IEnumerable<string?>? saved)
        => saved is null ? new() : Groups.Where(saved.Contains).ToList();

    /// <summary>La sección se ve plegada. Con el plegado apagado o el menú angosto no hay ninguna.</summary>
    public static bool IsFolded(string group, ICollection<string> folded, bool folding, bool compact)
        => folding && !compact && folded.Contains(group);

    /// <summary>La lista nueva al tocar el título de una sección.</summary>
    public static List<string> Toggle(IEnumerable<string> folded, string group)
    {
        var list = folded.ToList();
        if (!list.Remove(group)) list.Add(group);
        return Clean(list);
    }

    /// <summary>
    /// El título de una sección plegada se resalta cuando esconde la página abierta o el punto de versión nueva.
    /// </summary>
    public static bool Highlight(bool folded, bool hasSelected, bool hasDot) => folded && (hasSelected || hasDot);

    /// <summary>
    /// La próxima posición a la que se puede ir desde <paramref name="from"/>; <paramref name="visible"/> dice cuáles
    /// están a la vista. Si no hay otra, se queda donde está.
    /// </summary>
    public static int Step(IReadOnlyList<bool> visible, int from, int delta)
    {
        if (delta == 0) return from;
        int way = Math.Sign(delta), at = from;
        for (int left = Math.Abs(delta), i = from + way; i >= 0 && i < visible.Count && left > 0; i += way)
            if (visible[i]) { at = i; left--; }
        return at;
    }
}
