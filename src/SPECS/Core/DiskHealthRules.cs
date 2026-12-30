using System.Security.Cryptography;
using System.Text;

namespace Specs.Core;

/// <summary>Lo que se recuerda de la salud de un disco: el mejor valor visto y el último por el que se avisó.</summary>
public sealed class DiskHealthMark
{
    public double Best { get; set; }
    public double Warned { get; set; }
}

public enum DiskAlert { None, Low, Lost }

/// <summary>Cuándo avisar que un disco perdió salud. Sin acceso al disco: se puede probar.</summary>
public static class DiskHealthRules
{
    /// <summary>Caída (en puntos) desde el último aviso que merece otro.</summary>
    public const double Step = 5;

    /// <summary>Identifica al disco sin guardar su número de serie. Sin serie, por modelo y tamaño.</summary>
    public static string Key(string? serial, string? model, string? size)
    {
        string s = Clean(serial), m = Clean(model);
        string id = s.Length > 0 ? $"{m}|{s}" : $"{m}|{Clean(size)}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id)))[..16].ToLowerInvariant();
    }

    private static string Clean(string? s) => string.Join(' ', (s ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();

    /// <summary>
    /// Compara la salud actual con la marca. Se avisa cada vez que cae 5 puntos desde el último aviso (aunque sea
    /// de a poco). Una salud desconocida (menor que 0) no cambia nada.
    /// </summary>
    public static (DiskHealthMark? mark, DiskAlert alert) Check(DiskHealthMark? mark, double health)
    {
        if (double.IsNaN(health) || health < 0) return (mark, DiskAlert.None);
        if (mark is null) return (new DiskHealthMark { Best = health, Warned = health }, health < 50 ? DiskAlert.Low : DiskAlert.None);
        if (health > mark.Best) return (new DiskHealthMark { Best = health, Warned = health }, DiskAlert.None);
        if (health <= mark.Warned - Step) return (new DiskHealthMark { Best = mark.Best, Warned = health }, DiskAlert.Lost);
        return (mark, DiskAlert.None);
    }

    /// <summary>
    /// Pasa lo guardado por versiones anteriores (modelo|tamaño → salud) a la marca de un disco, solo si hay un
    /// único disco con ese modelo y tamaño: con dos iguales no se puede saber de cuál era.
    /// </summary>
    public static DiskHealthMark? FromOld(IReadOnlyDictionary<string, double> old, string oldId, int disksWithThatId)
        => disksWithThatId == 1 && old.TryGetValue(oldId, out var v) && v >= 0 ? new DiskHealthMark { Best = v, Warned = v } : null;
}
