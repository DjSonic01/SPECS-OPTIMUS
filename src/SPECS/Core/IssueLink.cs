namespace Specs.Core;

/// <summary>Arma la dirección de GitHub que abre un reporte nuevo ya completado.</summary>
public static class IssueLink
{
    public const string Repository = "https://github.com/DjSonic01/SPECS-OPTIMUS";
    public const int MaxLength = 6000;
    private const int MaxTitle = 80;

    /// <summary>Formulario según el idioma (están en .github/ISSUE_TEMPLATE).</summary>
    public static string Template(string lang) => lang == "es" ? "falla.yml" : "bug.yml";

    public static string Title(string what, string fallback)
    {
        var line = what.Trim().Split('\n')[0].Trim();
        return line.Length == 0 ? fallback : Cut(line, MaxTitle);
    }

    public static string Body(IEnumerable<(string Heading, string Text)> parts)
        => string.Join("\n\n", parts.Where(p => p.Text.Trim().Length > 0).Select(p => $"### {p.Heading}\n{p.Text.Trim().Replace("\r\n", "\n")}"));

    /// <summary>La dirección (de 6000 caracteres como mucho) y el texto que lleva, recortado si no entraba.</summary>
    public static (string Url, string Body) Build(string template, string title, string body)
    {
        string Url(string b) => $"{Repository}/issues/new?template={Escape(template)}&title={Escape(title)}&body={Escape(b)}";
        if (Url(body).Length <= MaxLength) return (Url(body), body);
        int low = 0, high = body.Length;   // el texto más largo que entra
        while (low < high)
        {
            int mid = (low + high + 1) / 2;
            if (Url(Cut(body, mid)).Length <= MaxLength) low = mid; else high = mid - 1;
        }
        var cut = Cut(body, low);
        return (Url(cut), cut);
    }

    private static string Cut(string s, int max)
    {
        if (s.Length <= max) return s;
        if (max < 1) return "";
        int n = max - 1;
        if (n > 0 && char.IsHighSurrogate(s[n - 1])) n--;   // sin partir un emoji al medio
        return s[..n] + "…";
    }

    private static string Escape(string s) => Uri.EscapeDataString(s);
}
