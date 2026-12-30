using System.Globalization;
using System.Text.RegularExpressions;

namespace Specs.Core;

/// <summary>Nombres, partes y vencimiento de los archivos de registro. Sin acceso al disco: se puede probar.</summary>
public static partial class LogRules
{
    public const int KeepDays = 14;
    public const long MaxTotal = 10L * 1024 * 1024;
    public const long MaxFile = 5L * 1024 * 1024;

    [GeneratedRegex(@"^specs-(\d{8})(?:-(\d{1,4}))?\.log$", RegexOptions.IgnoreCase)]
    private static partial Regex Pattern();

    public static string FileName(DateTime day, int part)
        => part <= 1 ? $"specs-{day:yyyyMMdd}.log" : $"specs-{day:yyyyMMdd}-{part}.log";

    private static (DateTime day, int part)? Parse(string name)
    {
        var m = Pattern().Match(name);
        if (!m.Success || !DateTime.TryParseExact(m.Groups[1].Value, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) return null;
        return (day, m.Groups[2].Success ? int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) : 1);
    }

    /// <summary>Parte del día en la que hay que escribir: la última, o la siguiente si ya pasó de 5 MB.</summary>
    public static int CurrentPart(IEnumerable<(string name, long length)> files, DateTime today)
    {
        int part = 1; long length = 0;
        foreach (var f in files)
            if (Parse(f.name) is { } p && p.day == today.Date && p.part >= part) { part = p.part; length = f.length; }
        return length > MaxFile ? part + 1 : part;
    }

    /// <summary>Archivos a borrar: los de más de 14 días y, si el total pasa de 10 MB, los más viejos (nunca los de hoy).</summary>
    public static List<string> ToDelete(IEnumerable<(string name, long length)> files, DateTime today)
    {
        var logs = files.Select(f => (f.name, f.length, at: Parse(f.name))).Where(f => f.at is not null)
                        .Select(f => (f.name, f.length, f.at!.Value.day, f.at.Value.part))
                        .OrderBy(f => f.day).ThenBy(f => f.part).ToList();
        var limit = today.Date.AddDays(-KeepDays);
        var delete = logs.Where(f => f.day < limit).Select(f => f.name).ToList();
        var rest = logs.Where(f => f.day >= limit).ToList();
        long total = rest.Sum(f => f.length);
        foreach (var f in rest)
        {
            if (total <= MaxTotal || f.day >= today.Date) break;
            delete.Add(f.name);
            total -= f.length;
        }
        return delete;
    }
}
