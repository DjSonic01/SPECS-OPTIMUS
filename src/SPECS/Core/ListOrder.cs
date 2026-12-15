namespace Specs.Core;

/// <summary>Aplica un orden guardado por nombre a una lista con orden predeterminado.</summary>
public static class ListOrder
{
    /// <summary>
    /// Ordena <paramref name="defaults"/> según <paramref name="order"/>. Los elementos que no están en el orden
    /// guardado (nuevos) se ubican justo después del elemento que los precede en el orden predeterminado.
    /// </summary>
    public static List<T> Apply<T>(IReadOnlyList<T> defaults, Func<T, string> key, IReadOnlyList<string>? order)
    {
        if (order is null || order.Count == 0) return defaults.ToList();
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < order.Count; i++) index.TryAdd(order[i], i);
        var result = defaults.Where(o => index.ContainsKey(key(o))).OrderBy(o => index[key(o)]).ToList();
        for (int i = 0; i < defaults.Count; i++)
        {
            var o = defaults[i];
            if (index.ContainsKey(key(o))) continue;
            int pos = 0;
            for (int j = i - 1; j >= 0; j--)
            {
                int k = result.IndexOf(defaults[j]);
                if (k >= 0) { pos = k + 1; break; }
            }
            result.Insert(pos, o);
        }
        return result;
    }
}
