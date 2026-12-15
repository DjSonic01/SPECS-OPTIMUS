namespace Specs.Core;

/// <summary>Criterios para ordenar unidades de almacenamiento.</summary>
public static class DriveSort
{
    public static readonly string[] Options =
    {
        "Letra (A → Z)", "Letra (Z → A)",
        "Tamaño (mayor a menor)", "Tamaño (menor a mayor)",
        "Salud (mejor a peor)", "Salud (peor a mejor)",
    };

    /// <summary>Ordena una lista usando letra, tamaño y salud (salud &lt; 0 = desconocida, va al final).</summary>
    public static IEnumerable<T> Apply<T>(IEnumerable<T> items, string mode, Func<T, string> letter, Func<T, double> size, Func<T, double> health)
        => mode switch
        {
            "Letra (Z → A)" => items.OrderByDescending(letter),
            "Tamaño (mayor a menor)" => items.OrderByDescending(size).ThenBy(letter),
            "Tamaño (menor a mayor)" => items.OrderBy(size).ThenBy(letter),
            "Salud (mejor a peor)" => items.OrderByDescending(x => health(x) < 0 ? -1 : health(x)).ThenBy(letter),
            "Salud (peor a mejor)" => items.OrderBy(x => health(x) < 0 ? 999 : health(x)).ThenBy(letter),
            _ => items.OrderBy(letter),
        };
}
