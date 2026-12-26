using System.Windows;
using System.Windows.Media;

namespace Specs.Controls;

/// <summary>
/// Trazado con la semántica del canvas (equivale a Path2D). Sirve también para precrear una forma una sola vez
/// (en coordenadas propias) y pintarla cada cuadro con <c>c.translate/scale</c> + <c>c.fill(trazado)</c>:
/// la geometría se arma la primera vez y queda congelada.
/// </summary>
internal sealed class Trazado
{
    private enum K : byte { Move, Line, Quad, Cubic, Close }
    private readonly record struct Cmd(K Kind, Point A, Point B, Point C);
    internal enum Shape { None, Ellipse, Rect }

    private const double Tau = Math.PI * 2;
    private readonly List<Cmd> _cmds = new();
    private StreamGeometry? _geo;
    private Point _start;
    private bool _open;   // hay subtrazado en curso

    /// <summary>Matriz que se aplica a los puntos a medida que entran (la usa el Lienzo si cambia la transformación a mitad de un trazado).</summary>
    internal Matrix? Pre;

    /// <summary>Atajo: el trazado es exactamente una elipse sin rotar o un rectángulo.</summary>
    internal Shape Simple { get; private set; }
    internal Rect SimpleBounds { get; private set; }

    // Elipse completa todavía sin convertir a curvas: casi siempre se pinta con el atajo y no hace falta.
    private (double X, double Y, double Rx, double Ry, double Start, double Delta)? _lazy;

    internal bool IsEmpty => _cmds.Count == 0 && _lazy is null;

    private void Flush()
    {
        if (_lazy is not { } e) return;
        _lazy = null;
        var (pre, shape) = (Pre, Simple);
        Pre = null;
        Curve(e.X, e.Y, e.Rx, e.Ry, 0, e.Start, e.Delta);
        (Pre, Simple) = (pre, shape);
    }

    internal void Clear()
    {
        _cmds.Clear(); _lazy = null; _geo = null; _open = false; Pre = null; Simple = Shape.None;
    }

    private Point P(double x, double y) => Pre is { } m ? m.Transform(new Point(x, y)) : new Point(x, y);

    private void Add(K kind, Point a, Point b = default, Point c = default)
    {
        _cmds.Add(new Cmd(kind, a, b, c));
        _geo = null; Simple = Shape.None;
    }

    private void Move(Point p) { Add(K.Move, p); _start = p; _open = true; }
    private void Line(Point p) { if (_open) Add(K.Line, p); else Move(p); }

    public void moveTo(double x, double y) { Flush(); Move(P(x, y)); }
    public void lineTo(double x, double y) { Flush(); Line(P(x, y)); }

    public void quadraticCurveTo(double cx, double cy, double x, double y)
    {
        Flush();
        var c = P(cx, cy);
        if (!_open) Move(c);
        Add(K.Quad, c, P(x, y));
    }

    public void bezierCurveTo(double c1x, double c1y, double c2x, double c2y, double x, double y)
    {
        Flush();
        var c = P(c1x, c1y);
        if (!_open) Move(c);
        Add(K.Cubic, c, P(c2x, c2y), P(x, y));
    }

    public void closePath()
    {
        Flush();
        if (!_open) return;
        var shape = Simple;   // cerrar una elipse completa no cambia nada
        Add(K.Close, default);
        Simple = shape;
        Move(_start);         // como en canvas: sigue un subtrazado nuevo desde el punto inicial
        Simple = shape;
    }

    public void rect(double x, double y, double w, double h)
    {
        bool first = IsEmpty && Pre is null;
        Flush();
        Move(P(x, y));
        Add(K.Line, P(x + w, y)); Add(K.Line, P(x + w, y + h)); Add(K.Line, P(x, y + h));
        Add(K.Close, default);
        Move(P(x, y));
        if (first) { Simple = Shape.Rect; SimpleBounds = new Rect(new Point(x, y), new Point(x + w, y + h)); }
    }

    public void arc(double x, double y, double r, double start, double end, bool ccw = false)
        => ellipse(x, y, r, r, 0, start, end, ccw);

    public void ellipse(double x, double y, double rx, double ry, double rotation, double start, double end, bool ccw = false)
    {
        if (!double.IsFinite(x + y + rx + ry + rotation + start + end)) return;
        rx = Math.Max(0, rx); ry = Math.Max(0, ry);

        // barrido igual que Chrome
        double delta;
        if (!ccw)
            delta = end - start >= Tau ? Tau : start > end ? Tau - (start - end) % Tau : end - start;
        else
            delta = start - end >= Tau ? -Tau : start < end ? -(Tau - (end - start) % Tau) : end - start;

        if (IsEmpty && Pre is null && rotation == 0 && Math.Abs(delta) == Tau)
        {
            _lazy = (x, y, rx, ry, start, delta);
            _geo = null;
            Simple = Shape.Ellipse;
            SimpleBounds = new Rect(x - rx, y - ry, rx * 2, ry * 2);
            return;
        }
        Flush();
        Curve(x, y, rx, ry, rotation, start, delta);
    }

    /// <summary>Arco de elipse como curvas de Bézier de a lo sumo un cuarto de vuelta.</summary>
    private void Curve(double x, double y, double rx, double ry, double rotation, double start, double delta)
    {
        double cos = Math.Cos(rotation), sin = Math.Sin(rotation);
        Point At(double px, double py) => P(x + px * cos - py * sin, y + px * sin + py * cos);

        double a = start;
        Line(At(rx * Math.Cos(a), ry * Math.Sin(a)));
        int n = (int)Math.Ceiling(Math.Abs(delta) / (Math.PI / 2) - 1e-9);
        double step = n > 0 ? delta / n : 0, k = 4.0 / 3 * Math.Tan(step / 4);
        for (int i = 0; i < n; i++)
        {
            double b = a + step;
            double ca = Math.Cos(a), sa = Math.Sin(a), cb = Math.Cos(b), sb = Math.Sin(b);
            Add(K.Cubic,
                At(rx * (ca - k * sa), ry * (sa + k * ca)),
                At(rx * (cb + k * sb), ry * (sb - k * cb)),
                At(rx * cb, ry * sb));
            a = b;
        }
    }

    /// <summary>Geometría congelada (regla «nonzero», la del canvas).</summary>
    internal Geometry Geometry
    {
        get
        {
            Flush();
            if (_geo is not null) return _geo;
            var g = new StreamGeometry { FillRule = FillRule.Nonzero };
            using (var ctx = g.Open())
            {
                for (int i = 0; i < _cmds.Count; i++)
                {
                    if (_cmds[i].Kind != K.Move) continue;
                    int end = i + 1;
                    while (end < _cmds.Count && _cmds[end].Kind is not (K.Move or K.Close)) end++;
                    bool closed = end < _cmds.Count && _cmds[end].Kind == K.Close;
                    if (end == i + 1) continue;   // un punto suelto no pinta nada
                    ctx.BeginFigure(_cmds[i].A, true, closed);
                    for (int j = i + 1; j < end; j++)
                    {
                        var c = _cmds[j];
                        if (c.Kind == K.Line) ctx.LineTo(c.A, true, false);
                        else if (c.Kind == K.Quad) ctx.QuadraticBezierTo(c.A, c.B, true, false);
                        else ctx.BezierTo(c.A, c.B, c.C, true, false);
                    }
                }
            }
            g.Freeze();
            return _geo = g;
        }
    }
}
