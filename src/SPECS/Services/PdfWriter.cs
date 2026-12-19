using System.IO;
using System.Text;

namespace Specs.Services;

/// <summary>
/// Minimal dependency-free PDF generator: A4 pages, Helvetica, headings,
/// key/value lines and colored severity dots. Enough for a clean text report
/// without shipping a PDF library inside the exe.
/// </summary>
public sealed class PdfWriter
{
    private const double PageW = 595.28, PageH = 841.89; // A4 points
    private const double Margin = 46;
    private readonly List<StringBuilder> _pages = new();
    private StringBuilder _content = new();
    private double _y = PageH - Margin;

    public PdfWriter() => NewPage();

    private void NewPage()
    {
        _content = new StringBuilder();
        _pages.Add(_content);
        _y = PageH - Margin;
    }

    private void EnsureSpace(double needed)
    {
        if (_y - needed < Margin) NewPage();
    }

    /// <summary>Traduce conservando la sangría inicial («   Salud» → «   Health»).</summary>
    private static string Tr(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        int lead = text.Length - text.TrimStart().Length;
        return text[..lead] + Specs.Core.L.T(text[lead..]);
    }

    public void Title(string text)
    {
        text = Tr(text);
        EnsureSpace(40);
        int size = text.Length > 40 ? 15 : 22;   // los títulos largos se achican para no salirse de la página
        _content.AppendLine($"BT /F2 {size} Tf 0.23 0.51 0.96 rg {Margin:0.##} {_y:0.##} Td ({Esc(text)}) Tj ET");
        _y -= 30;
    }

    public void Heading(string text)
    {
        text = Tr(text);
        EnsureSpace(34);
        _y -= 10;
        _content.AppendLine($"BT /F2 13 Tf 0.35 0.61 1 rg {Margin:0.##} {_y:0.##} Td ({Esc(text)}) Tj ET");
        _y -= 6;
        _content.AppendLine($"0.35 0.61 1 RG 0.7 w {Margin:0.##} {_y:0.##} m {PageW - Margin:0.##} {_y:0.##} l S");
        _y -= 14;
    }

    public void KeyValue(string key, string value, (double r, double g, double b)? dot = null)
    {
        key = Tr(key); value = Tr(value ?? "");
        foreach (var chunk in Wrap(value, 68))
        {
            EnsureSpace(14);
            if (dot is { } c && chunk == Wrap(value, 68).First())
            {
                _content.AppendLine($"{c.r:0.##} {c.g:0.##} {c.b:0.##} rg {Margin + 2:0.##} {_y + 2:0.##} 4 4 re f");
            }
            _content.AppendLine($"BT /F1 9 Tf 0.55 0.58 0.62 rg {Margin + 12:0.##} {_y:0.##} Td ({Esc(key)}) Tj ET");
            _content.AppendLine($"BT /F1 9 Tf 0.12 0.13 0.15 rg {Margin + 190:0.##} {_y:0.##} Td ({Esc(chunk)}) Tj ET");
            key = ""; // continuation lines
            _y -= 13;
        }
    }

    /// <summary>Gráfico de barras horizontales: etiqueta, barra proporcional (0..1) y valor.</summary>
    public void BarChart(string title, IReadOnlyList<(string Label, double Fraction, string Value, (double r, double g, double b) Color)> bars)
    {
        if (bars.Count == 0) return;
        title = Tr(title);
        EnsureSpace(26 + Math.Min(bars.Count, 6) * 18);
        _content.AppendLine($"BT /F2 10 Tf 0.2 0.22 0.25 rg {Margin:0.##} {_y:0.##} Td ({Esc(title)}) Tj ET");
        _y -= 16;
        const double barX = Margin + 175, barW = 250, barH = 9;
        foreach (var (label0, frac, value0, c) in bars)
        {
            string label = Tr(label0), value = Tr(value0);
            EnsureSpace(18);
            double f = Math.Clamp(double.IsNaN(frac) ? 0 : frac, 0, 1);
            _content.AppendLine($"BT /F1 9 Tf 0.3 0.32 0.36 rg {Margin + 4:0.##} {_y:0.##} Td ({Esc(label.Length > 40 ? label[..40] + "..." : label)}) Tj ET");
            _content.AppendLine($"0.92 0.93 0.95 rg {barX:0.##} {_y - 1:0.##} {barW:0.##} {barH:0.##} re f");
            if (f > 0) _content.AppendLine($"{c.r:0.###} {c.g:0.###} {c.b:0.###} rg {barX:0.##} {_y - 1:0.##} {barW * f:0.##} {barH:0.##} re f");
            _content.AppendLine($"BT /F2 9 Tf 0.12 0.13 0.15 rg {barX + barW + 10:0.##} {_y:0.##} Td ({Esc(value)}) Tj ET");
            _y -= 17;
        }
        _y -= 8;
    }

    public void Paragraph(string text)
    {
        text = Tr(text);
        foreach (var line in Wrap(text, 100))
        {
            EnsureSpace(13);
            _content.AppendLine($"BT /F1 9 Tf 0.2 0.22 0.25 rg {Margin:0.##} {_y:0.##} Td ({Esc(line)}) Tj ET");
            _y -= 12;
        }
        _y -= 4;
    }

    private static IEnumerable<string> Wrap(string text, int width)
    {
        text = text.Replace("\r", "").Replace("\n", " ");
        if (text.Length <= width) { yield return text; yield break; }
        var words = text.Split(' ');
        var line = new StringBuilder();
        foreach (var w in words)
        {
            if (line.Length + w.Length + 1 > width)
            {
                yield return line.ToString();
                line.Clear();
            }
            if (line.Length > 0) line.Append(' ');
            line.Append(w);
        }
        if (line.Length > 0) yield return line.ToString();
    }

    private static string Esc(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (char ch in s)
        {
            if (ch is '(' or ')' or '\\') sb.Append('\\').Append(ch);
            else if (ch < 32 || (ch > 126 && ch < 160) || ch > 255) sb.Append(TransliterateChar(ch)); // Helvetica WinAnsi-safe fallback
            else sb.Append(ch);
        }
        return sb.ToString();
    }

    private static string TransliterateChar(char ch) => ch switch
    {
        '°' => "deg", '±' => "+/-", '—' or '–' => "-", '≈' => "~", '×' => "x",
        '‘' or '’' => "'", '“' or '”' => "\"", '…' => "...",
        _ => "?"
    };

    public void Save(string path)
    {
        var sb = new StringBuilder();
        var offsets = new List<long>();
        void Obj(string body)
        {
            offsets.Add(Encoding.Latin1.GetByteCount(sb.ToString()));
            sb.Append(body);
        }

        sb.Append("%PDF-1.4\n");
        int pageCount = _pages.Count;

        // 1: catalog, 2: pages, 3: F1, 4: F2, then per page: content obj + page obj
        Obj("1 0 obj << /Type /Catalog /Pages 2 0 R >> endobj\n");

        var kids = string.Join(" ", Enumerable.Range(0, pageCount).Select(i => $"{7 + i * 2} 0 R"));
        Obj($"2 0 obj << /Type /Pages /Kids [{kids}] /Count {pageCount} >> endobj\n");
        Obj("3 0 obj << /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >> endobj\n");
        Obj("4 0 obj << /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >> endobj\n");
        Obj("5 0 obj << /ProcSet [/PDF /Text] /Font << /F1 3 0 R /F2 4 0 R >> >> endobj\n");

        for (int i = 0; i < pageCount; i++)
        {
            string stream = _pages[i].ToString();
            int len = Encoding.Latin1.GetByteCount(stream);
            Obj($"{5 + i * 2 + 1} 0 obj << /Length {len} >> stream\n{stream}endstream endobj\n");
            Obj($"{5 + i * 2 + 2} 0 obj << /Type /Page /Parent 2 0 R /MediaBox [0 0 {PageW:0.##} {PageH:0.##}] /Resources 5 0 R /Contents {5 + i * 2 + 1} 0 R >> endobj\n");
        }

        long xrefPos = Encoding.Latin1.GetByteCount(sb.ToString());
        int objCount = offsets.Count + 1;
        sb.Append($"xref\n0 {objCount}\n0000000000 65535 f \n");
        foreach (var off in offsets)
            sb.Append($"{off:0000000000} 00000 n \n");
        sb.Append($"trailer << /Size {objCount} /Root 1 0 R >>\nstartxref\n{xrefPos}\n%%EOF");

        File.WriteAllText(path, sb.ToString(), Encoding.Latin1);
    }
}
