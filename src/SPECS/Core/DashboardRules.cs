namespace Specs.Core;

/// <summary>Bloques del Panel: en qué orden van y cuáles se ocultan. Los nombres internos no cambian (se guardan).</summary>
public static class DashboardRules
{
    public const string Live = "live", Cores = "cores", Gpu = "gpu", Status = "status", Programs = "programs", Disks = "disks", Hardware = "hardware";

    /// <summary>Todos los bloques en su orden de fábrica.</summary>
    public static readonly IReadOnlyList<string> Blocks = new[] { Live, Cores, Gpu, Status, Programs, Disks, Hardware };

    /// <summary>
    /// El orden guardado, completo: sin repetidos ni nombres desconocidos, y con los que faltan (una lista incompleta
    /// o un bloque de una versión más nueva) detrás del que tienen antes en el orden de fábrica.
    /// </summary>
    public static List<string> Order(IEnumerable<string>? saved)
    {
        var order = new List<string>();
        foreach (var name in saved ?? Array.Empty<string>())
            if (name is not null && Blocks.Contains(name) && !order.Contains(name)) order.Add(name);
        for (int i = 0; i < Blocks.Count; i++)
        {
            if (order.Contains(Blocks[i])) continue;
            int at = 0;
            for (int j = i - 1; j >= 0; j--)
                if (order.IndexOf(Blocks[j]) is >= 0 and var found) { at = found + 1; break; }
            order.Insert(at, Blocks[i]);
        }
        return order;
    }

    /// <summary>Los ocultos. Si la lista ocultara todo, el primero del orden queda a la vista.</summary>
    public static HashSet<string> Hidden(IEnumerable<string>? saved, IReadOnlyList<string> order)
    {
        var hidden = (saved ?? Array.Empty<string>()).Where(n => n is not null && Blocks.Contains(n)).ToHashSet();
        if (hidden.Count >= Blocks.Count && order.Count > 0) hidden.Remove(order[0]);
        return hidden;
    }

    /// <summary>Siempre tiene que quedar al menos un bloque a la vista.</summary>
    public static bool CanHide(IReadOnlySet<string> hidden, string name) =>
        Blocks.Contains(name) && !hidden.Contains(name) && Blocks.Count - hidden.Count > 1;

    /// <summary>Mueve un bloque a la posición pedida (acotada). Devuelve el orden nuevo.</summary>
    public static List<string> Move(IReadOnlyList<string> order, string name, int to)
    {
        var list = order.ToList();
        if (!list.Remove(name)) return list;
        list.Insert(Math.Clamp(to, 0, list.Count), name);
        return list;
    }

    /// <summary>true si es el orden de fábrica y no hay nada oculto.</summary>
    public static bool IsDefault(IReadOnlyList<string> order, IReadOnlySet<string> hidden) => hidden.Count == 0 && order.SequenceEqual(Blocks);

    /// <summary>Los medidores, los núcleos y la placa de video muestran datos en vivo: sin ellos no hace falta medir.</summary>
    public static bool NeedsLive(IReadOnlySet<string> hidden) => !(hidden.Contains(Live) && hidden.Contains(Cores) && hidden.Contains(Gpu));

    /// <summary>Los programas sólo se miden si el bloque se ve.</summary>
    public static bool NeedsPrograms(IReadOnlySet<string> hidden) => !hidden.Contains(Programs);
}
