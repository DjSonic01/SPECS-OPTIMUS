using System.Text.Json;

namespace Specs.Core;

public enum NoticeKind { Info, Warning, Update }

/// <summary>Un aviso guardado. El título y el texto ya están en el idioma en que se mostraron.</summary>
public sealed class Notice
{
    public DateTime When { get; set; }
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
    public NoticeKind Kind { get; set; }
    public bool Read { get; set; }
}

/// <summary>Reglas de la lista de avisos: los últimos 50, el más nuevo primero.</summary>
public static class NoticeRules
{
    public const int Max = 50;
    private const int MaxTitle = 200, MaxText = 1000;

    public static void Add(List<Notice> list, Notice notice)
    {
        notice.Title = Cut(notice.Title, MaxTitle);
        notice.Text = Cut(notice.Text, MaxText);
        list.Insert(0, notice);
        if (list.Count > Max) list.RemoveRange(Max, list.Count - Max);
    }

    public static string Write(IEnumerable<Notice> list) => JsonSerializer.Serialize(list.Take(Max));

    /// <summary>Un archivo dañado o ajeno da una lista vacía o recortada, nunca un error.</summary>
    public static List<Notice> Read(string json)
    {
        var result = new List<Notice>();
        try
        {
            foreach (var n in JsonSerializer.Deserialize<List<Notice?>>(json) ?? new())
            {
                if (n is null || result.Count >= Max) continue;
                n.Title = Cut(n.Title, MaxTitle);
                n.Text = Cut(n.Text, MaxText);
                if (!Enum.IsDefined(n.Kind)) n.Kind = NoticeKind.Info;
                result.Add(n);
            }
        }
        catch (JsonException) { /* archivo dañado: sale lo que se pudo leer; lo anota quien lo carga */ }
        return result;
    }

    private static string Cut(string? s, int max) => s is null ? "" : s.Length <= max ? s : s[..(max - 1)] + "…";
}
