using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Specs.Controls;

/// <summary>Valor de fillStyle/strokeStyle: color CSS, <see cref="Color"/> o <see cref="Degradado"/>.</summary>
internal readonly struct Estilo
{
    internal readonly Color Color;
    internal readonly Degradado? Grad;
    internal readonly bool Valid;

    private Estilo(Color c, Degradado? g, bool valid) { Color = c; Grad = g; Valid = valid; }

    public static implicit operator Estilo(Color c) => new(c, null, true);
    public static implicit operator Estilo(Degradado g) => new(default, g, true);
    public static implicit operator Estilo(string css) => TryParse(css, out var c) ? new(c, null, true) : default;

    private static readonly Dictionary<string, Color?> Cache = new();

    /// <summary>#rgb, #rrggbb, #rrggbbaa, rgb(), rgba() y transparent. Lo demás no vale (el canvas lo ignora).</summary>
    internal static bool TryParse(string css, out Color color)
    {
        if (!Cache.TryGetValue(css, out var c))
        {
            if (Cache.Count > 4000) Cache.Clear();   // colores armados con alfa variable en cada cuadro
            Cache[css] = c = Parse(css.Trim());
        }
        color = c ?? default;
        return c is not null;
    }

    private static Color? Parse(string s)
    {
        if (s.StartsWith('#'))
        {
            var hex = s[1..];
            if (hex.Length == 3) hex = string.Concat(hex[0], hex[0], hex[1], hex[1], hex[2], hex[2]);
            if (hex.Length == 6) hex += "FF";
            return hex.Length == 8 && uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v)
                ? Color.FromArgb((byte)v, (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8))
                : null;
        }
        if (s == "transparent") return Color.FromArgb(0, 0, 0, 0);
        int open = s.IndexOf('(');
        if (!s.StartsWith("rgb") || open < 0 || !s.EndsWith(')')) return null;
        var parts = s[(open + 1)..^1].Split(',');
        if (parts.Length is not (3 or 4)) return null;
        Span<double> n = stackalloc double[] { 0, 0, 0, 1 };
        for (int i = 0; i < parts.Length; i++)
            if (!double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out n[i])) return null;
        return Lienzo.Rgba(n[0], n[1], n[2], n[3]);
    }
}

/// <summary>
/// CanvasGradient en coordenadas del lienzo al momento de pintar. Conviene crearlo una vez y guardarlo:
/// sus pinceles se congelan y se reutilizan (uno por nivel de globalAlpha).
/// </summary>
internal sealed class Degradado
{
    private readonly double _x0, _y0, _r0, _x1, _y1, _r1;
    private readonly bool _radial;
    private readonly List<(double Off, Color Color)> _stops = new();
    private readonly Dictionary<byte, Brush> _brushes = new();
    private readonly Dictionary<PenKey, Pen> _pens = new();

    internal Degradado(double x0, double y0, double x1, double y1)
    { _x0 = x0; _y0 = y0; _x1 = x1; _y1 = y1; }

    internal Degradado(double x0, double y0, double r0, double x1, double y1, double r1)
    { _radial = true; _x0 = x0; _y0 = y0; _r0 = Math.Max(0, r0); _x1 = x1; _y1 = y1; _r1 = Math.Max(0, r1); }

    public void addColorStop(double offset, Color color)
    {
        offset = Math.Clamp(offset, 0, 1);
        int i = _stops.Count;
        while (i > 0 && _stops[i - 1].Off > offset) i--;
        _stops.Insert(i, (offset, color));
        _brushes.Clear(); _pens.Clear();
    }

    public void addColorStop(double offset, string css)
    {
        if (Estilo.TryParse(css, out var c)) addColorStop(offset, c);
    }

    internal Brush Brush(byte alpha)
    {
        if (_brushes.TryGetValue(alpha, out var b)) return b;
        b = Build();
        if (b.IsFrozen) return b;   // transparente
        b.Opacity = alpha / 255.0;
        b.Freeze();
        return _brushes[alpha] = b;
    }

    internal Pen Pen(byte alpha, in PenKey key)
    {
        var k = key with { Argb = alpha };
        if (_pens.TryGetValue(k, out var p)) return p;
        if (_pens.Count > 512) _pens.Clear();
        return _pens[k] = k.Make(Brush(alpha));
    }

    private Brush Build()
    {
        // casos en los que el canvas no pinta nada
        if (_stops.Count == 0 || (!_radial && _x0 == _x1 && _y0 == _y1) || (_radial && _r0 == _r1 && _x0 == _x1 && _y0 == _y1))
            return Brushes.Transparent;

        var stops = new GradientStopCollection(_stops.Count);
        if (!_radial)
        {
            foreach (var (o, c) in _stops) stops.Add(new GradientStop(c, o));
            return new LinearGradientBrush(stops)
            { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(_x0, _y0), EndPoint = new Point(_x1, _y1) };
        }

        // Radial: WPF tiene un foco y una elipse exterior. El foco es el punto donde el radio del cono vale 0
        // y las paradas se corren para que la primera caiga en el círculo interior.
        bool flip = _r0 > _r1;
        var (ix, iy, ir, ox, oy, or) = flip ? (_x1, _y1, _r1, _x0, _y0, _r0) : (_x0, _y0, _r0, _x1, _y1, _r1);
        if (or <= 0) return Brushes.Transparent;
        double f = or > ir ? -ir / (or - ir) : 0;
        foreach (var (o, c) in _stops) stops.Add(new GradientStop(c, ((flip ? 1 - o : o) * (or - ir) + ir) / or));
        return new RadialGradientBrush(stops)
        {
            MappingMode = BrushMappingMode.Absolute,
            Center = new Point(ox, oy), RadiusX = or, RadiusY = or,
            GradientOrigin = new Point(ix + (ox - ix) * f, iy + (oy - iy) * f),
        };
    }
}

/// <summary>Clave de caché de un lápiz (Argb = color sólido, o alfa si es de un degradado).</summary>
internal readonly record struct PenKey(uint Argb, double Width, PenLineCap Cap, PenLineJoin Join, double Miter)
{
    internal Pen Make(Brush b, DashStyle? dash = null)
    {
        var p = new Pen(b, Width) { StartLineCap = Cap, EndLineCap = Cap, DashCap = Cap, LineJoin = Join, MiterLimit = Miter };
        if (dash is not null) p.DashStyle = dash;
        p.Freeze();
        return p;
    }
}
