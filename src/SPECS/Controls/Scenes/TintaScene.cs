using System.Windows.Media;
using static Specs.Controls.Boceto;

namespace Specs.Controls;

/// <summary>Reino de Tinta: cavernas dibujadas a pluma, hongos que se encienden, luciérnagas y un caracol
/// farolero que nunca se apura.</summary>
internal sealed partial class TintaScene : ILoadScene
{
    private const string Ink = "#0c1220";

    private double W, H, S;
    private SceneLoad _load = SceneLoad.Empty;

    private readonly record struct Shroom(double X, double K, int V, double P, double B);
    private readonly record struct Fly(double X, double Y, double R, double V, double P, double Z);
    private Shroom[] _shrooms = [];
    private Fly[] _flies = [];
    private (double X, double L, double P, int N)[] _vines = [];
    private (double X, double Y, double R, double V, double F)[] _spores = [];
    private static readonly (double X, double P)[] Drips = [(.42, .9), (.68, 2.3), (.9, 4.1)];

    private double FloorY(double x) => H - (112 + 26 * Math.Sin(x / W * 7 + 1) + 14 * Math.Sin(x / W * 17)) * S;

    public void SetLoad(in SceneLoad load) => _load = load;

    public void Resize(double w, double h)
    {
        W = w; H = h; S = h / 768;
        var R = new Rng(23);
        ReadOnlySpan<(double X, double K, int V)> set = [(.27, 1.1, 0), (.335, .62, 1), (.49, .8, 0), (.545, 1.5, 1), (.62, .6, 0), (.74, 1.05, 0), (.79, 2.1, 1), (.87, .9, 0), (.94, 1.35, 1)];
        _shrooms = new Shroom[set.Length];
        for (int i = 0; i < set.Length; i++)
        {
            double p = R.Next(0, TAU);
            R.Next(4, 7);   // el boceto saca un número más: hay que respetar la secuencia
            _shrooms[i] = new Shroom(set[i].X * w, set[i].K, set[i].V, p, R.Next(-.16, .16));
        }
        _flies = new Fly[60];
        for (int i = 0; i < _flies.Length; i++) _flies[i] = new Fly(R.Next(.05, 1), R.Next(.2, .86), R.Next(20, 90), R.Next(.12, .4), R.Next(0, TAU), R.Next(1.4, 3));
        _vines = new (double, double, double, int)[15];
        for (int i = 0; i < _vines.Length; i++) _vines[i] = (R.Next(.18, 1), R.Next(70, 270), R.Next(0, TAU), (int)R.Next(2, 5));
        _spores = new (double, double, double, double, double)[40];
        for (int i = 0; i < _spores.Length; i++) _spores[i] = (R.Next(), R.Next(), R.Next(.7, 2), R.Next(4, 12), R.Next(0, TAU));
    }

    // ---------- capa fija ----------

    /// <summary>Plumeado: rayitas paralelas que dan sombra.</summary>
    private void Hatch(Lienzo c, Rng R, double x, double y, double w, double h, int n, double a, string col)
    {
        c.strokeStyle = col; c.lineWidth = 1.1 * S;
        for (int i = 0; i < n; i++)
        {
            double X = x + R.Next(0, w), Y = y + R.Next(0, h), l = R.Next(9, 26) * S;
            c.strokeLine(X, Y, X + Math.Cos(a) * l, Y + Math.Sin(a) * l);
        }
    }

    /// <summary>Techo y piso recortados con estalactitas.</summary>
    private void Cave(Lienzo c, uint seed, double top, double bot, string col, string edge, double sp, string hc)
    {
        var R = new Rng(seed);
        var up = new List<double> { 0, -10 };
        var dn = new List<double> { 0, H + 10 };
        double x = -20 * S;
        while (x < W + 60 * S)
        {
            double w = R.Next(40, 110) * S * sp;
            double d = top * S * R.Next(.55, 1.05);
            if (R.Next() < .4) d += R.Next(30, 110) * S * sp;
            up.AddRange([x, top * S * R.Next(.35, .6), x + w * .5, d]);
            x += w;
        }
        up.AddRange([W + 20, -10]);
        Cut(c, up, col, edge);
        x = -20 * S;
        while (x < W + 60 * S)
        {
            double w = R.Next(50, 130) * S * sp;
            double y0 = H - bot * S * R.Next(.6, .85);
            double y1 = H - bot * S * R.Next(.8, 1.15);
            if (R.Next() < .3) y1 -= R.Next(20, 90) * S * sp;
            dn.AddRange([x, y0, x + w * .5, y1]);
            x += w;
        }
        dn.AddRange([W + 20, H + 10]);
        Cut(c, dn, col, edge);
        Hatch(c, R, 0, 0, W, top * S * .55, 260, 1.1, hc);
        Hatch(c, R, 0, H - bot * S * .6, W, bot * S * .6, 260, 1.1, hc);
    }

    /// <summary>Recorte relleno, con el borde dibujado sin las esquinas de cierre.</summary>
    private void Cut(Lienzo c, List<double> p, string fill, string edge)
    {
        var all = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(p);
        Poly(c, all, fill);
        Line(c, all[2..^2], edge, 2 * S);
    }

    public void Still(Lienzo c, double w, double h)
    {
        c.fillStyle = Vg(c, 0, H, "#16263c", "#2a5560", "#4b8579", "#274a58", "#101b2c"); c.fillRect(0, 0, W, H);
        Glow(c, W * .66, H * .46, 460 * S, Color.FromRgb(190, 240, 205), .42);
        var R = new Rng(9);
        // arcos lejanos
        foreach (var (ax, k, col) in new[] { (.36, 1.1, "#325f68"), (.66, 1.5, "#37696e"), (.94, 1.2, "#2f5a65") })
        {
            double X = ax * W, aw = 170 * k * S, y = H * .78, ah = 330 * k * S;
            c.fillStyle = col; c.beginPath(); c.moveTo(X - aw, H); c.lineTo(X - aw, y - ah * .5);
            c.quadraticCurveTo(X - aw * .9, y - ah, X, y - ah); c.quadraticCurveTo(X + aw * .9, y - ah, X + aw, y - ah * .5);
            c.lineTo(X + aw, H); c.lineTo(X + aw * .66, H); c.lineTo(X + aw * .62, y - ah * .42);
            c.quadraticCurveTo(X + aw * .5, y - ah * .78, X, y - ah * .78); c.quadraticCurveTo(X - aw * .5, y - ah * .78, X - aw * .62, y - ah * .42);
            c.lineTo(X - aw * .66, H); c.closePath(); c.fill();
            c.strokeStyle = "rgba(12,24,36,.45)"; c.lineWidth = 1.6 * S; c.stroke();
            Hatch(c, R, X - aw, y - ah * .5, aw * .34, ah * .8, 46, 1.2, "rgba(12,24,36,.4)");
            Hatch(c, R, X + aw * .64, y - ah * .5, aw * .34, ah * .8, 46, 1.2, "rgba(12,24,36,.4)");
        }
        Cave(c, 31, 150, 150, "#234552", "#17303e", 1.25, "rgba(12,24,36,.45)");
        c.fillStyle = Vg(c, H * .5, H, "rgba(120,200,180,0)", "rgba(120,200,180,.20)"); c.fillRect(0, H * .5, W, H * .5);
        Cave(c, 52, 104, 120, "#172c3d", "#0e1c2b", 1, "rgba(90,150,160,.16)");
        // puente colgante
        double y0 = H * .6;
        for (int i = 0; i <= 22; i++)
        {
            double k = i / 22.0, x = Lerp(W * .56, W * .86, k), y = y0 + Math.Sin(k * Math.PI) * 46 * S;
            Rect(c, x, y, 13 * S, 5 * S, Ink);
            Line(c, [x + 6 * S, y, x + 6 * S, y - 34 * S], Ink, 1.4 * S);
        }
        Rope(c, y0, 34, 2.4 * S);
        Rope(c, y0, -3, 3 * S);
        // suelo de primer plano
        var p = new List<double> { -10, H + 10 };
        for (double x = -10; x <= W + 20; x += 14 * S) p.AddRange([x, FloorY(x)]);
        p.AddRange([W + 20, H + 10]);
        Cut(c, p, Ink, "#2f5563");
        Hatch(c, new Rng(3), 0, H - 104 * S, W, 104 * S, 300, .9, "rgba(120,180,180,.13)");
        var G = new Rng(14);
        c.strokeStyle = Ink;
        for (int i = 0; i < 130; i++)
        {
            double x = G.Next(0, W), y = FloorY(x), l = G.Next(8, 30) * S, a = G.Next(-.5, .5);
            c.lineWidth = G.Next(1, 2.6) * S;
            c.beginPath(); c.moveTo(x, y + 3 * S); c.quadraticCurveTo(x + a * l * .3, y - l * .6, x + a * l, y - l); c.stroke();
        }
    }

    private void Rope(Lienzo c, double y0, double d, double lw)
    {
        Span<double> p = stackalloc double[46];
        for (int i = 0; i <= 22; i++)
        {
            double k = i / 22.0;
            p[i * 2] = Lerp(W * .56, W * .86, k) + 6 * S;
            p[i * 2 + 1] = y0 + Math.Sin(k * Math.PI) * 46 * S - d * S;
        }
        Line(c, p, Ink, lw);
    }

    // ---------- capa móvil ----------

    public void Draw(Lienzo c, double w, double h, double t)
    {
        double cpu = _load.Cpu;
        foreach (var (vx, len, p, n) in _vines)
        {
            double X = vx * W, s = Math.Sin(t * .6 + p) * 9 * S, L = len * S;
            c.strokeStyle = Ink; c.lineWidth = 2.2 * S;
            c.beginPath(); c.moveTo(X, 0); c.quadraticCurveTo(X + s * .3, L * .6, X + s, L); c.stroke();
            for (int i = 0; i < n + 3; i++)
            {
                double k = .35 + i / (n + 3.0) * .62;
                Oval(c, X + s * k * k + (i % 2 != 0 ? 5 : -5) * S, L * k, 5 * S, 2.4 * S, Ink, i % 2 != 0 ? .5 : -.5);
            }
            Oval(c, X + s, L + 4 * S, 3.4 * S, 4.6 * S, Lienzo.Rgba(126, 238, 214, .4 + .4 * Math.Sin(t + p)));
        }
        foreach (var (dx, p) in Drips)
        {
            double k = (t + p) % 4.4 / 4.4, X = dx * W, y1 = FloorY(X);
            if (k < .3) Oval(c, X, Lerp(120 * S, y1, k / .3 * (k / .3)), 2 * S, 5 * S, "#bfeee4");
            else if (k < .55)
            {
                double r = (k - .3) / .25;
                c.strokeStyle = Lienzo.Rgba(191, 238, 228, 1 - r); c.lineWidth = 1.6 * S;
                c.beginPath(); c.ellipse(X, y1, 34 * r * S, 7 * r * S, 0, 0, TAU); c.stroke();
            }
        }
        double e = t % 38 - 28, sx = W * 1.06 - t * 9 * S % (W * .86);
        foreach (var m in _shrooms)
        {
            double near = Sm(1 - Math.Abs(m.X - sx) / (190 * S));
            double wave = e > 0 && e < 11 ? Sm(1 - Math.Abs(m.X - Lerp(W * 1.12, W * .1, e / 9)) / (330 * S)) : 0;
            DrawShroom(c, m, t, Clamp(.16 + cpu * .5 + .10 * Math.Sin(t * 1.1 + m.P) + near * .7 + wave, 0, 1));
        }
        Snail(c, t);
        Moth(c, t);
        double count = 12 + cpu * 48;
        var light = Color.FromRgb(255, 224, 130);
        for (int i = 0; i < _flies.Length && i < count; i++)
        {
            var f = _flies[i];
            double X = f.X * W + Math.Cos(t * f.V + f.P) * f.R * S, Y = f.Y * H + Math.Sin(t * f.V * 1.6 + f.P) * f.R * .6 * S;
            double a = (.35 + .65 * Math.Abs(Math.Sin(t * 1.4 + f.P))) * Math.Min(1, count - i);   // la última se va encendiendo
            Glow(c, X, Y, 17 * S, light, .5 * a);
            double z = f.Z * S * Math.Min(1, count - i);
            Oval(c, X, Y, z, z, "#fff2b8");
        }
        foreach (var (x, y, r, v, f) in _spores)
            Oval(c, x * W + Math.Sin(t * .3 + f) * 24 * S, ((y * H - t * v * S) % H + H) % H, r * S, r * S, "rgba(200,245,230,.32)");
    }
}
