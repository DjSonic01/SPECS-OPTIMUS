using System.Globalization;
using System.Text;

namespace Specs.Core;

/// <summary>Categorías, favoritas y buscador de skins.</summary>
public static class SkinRules
{
    public const string All = "Todas", Favorites = "Favoritas";

    /// <summary>En el orden en que se muestran. Cada skin declara la suya en <c>ThemeService</c>.</summary>
    public static readonly string[] Categories =
        { "Juegos", "Cómic", "Argentina", "DJ", "Ciudades y neón", "Clásicos", "Mar", "PC y técnica" };

    /// <summary>Lo pone la interfaz, que conoce la lista de temas; sin eso no se puede comprobar el nombre.</summary>
    public static Func<string, bool>? ThemeExists { get; set; }

    public static bool IsKnownTheme(string name) => ThemeExists?.Invoke(name) ?? true;

    /// <summary>Minúsculas y sin tildes, para comparar.</summary>
    public static string Fold(string? text)
    {
        var b = new StringBuilder();
        foreach (var c in (text ?? "").Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) b.Append(char.ToLowerInvariant(c));
        return b.ToString();
    }

    /// <summary>Todas las palabras buscadas aparecen en alguno de los textos.</summary>
    public static bool Matches(string? query, params string[] texts)
    {
        var all = Fold(string.Join("\n", texts));
        return Fold(query).Split(' ', StringSplitOptions.RemoveEmptyEntries).All(w => all.Contains(w, StringComparison.Ordinal));
    }

    /// <summary>¿La skin entra en la ficha elegida?</summary>
    public static bool InFilter(string filter, string category, bool favorite)
        => filter == All || (filter == Favorites ? favorite : filter == category);
}
