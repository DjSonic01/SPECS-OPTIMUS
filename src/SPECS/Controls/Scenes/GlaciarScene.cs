using System.Windows;

namespace Specs.Controls;

/// <summary>Glaciar Perito Moreno: pared de hielo, lago turquesa, cordillera, lengas y pasarela.
/// Glaciar Perito Moreno. Acá, el paisaje fijo; la pared y el bloque, en GlaciarScene.Pared.cs;
/// lo que se mueve (y el armado), en GlaciarScene.Movil.cs.</summary>
internal sealed partial class GlaciarScene : ISkinScene
{
    private const double TAU = Math.PI * 2;

    private double W, H, S;
    private Wall _wall = null!;
    private Block _block = null!;

    // ---------- utilidades ----------
    private static double Lerp(double a, double b, double k) => a + (b - a) * k;
    private static double Sm(double k) { k = Math.Clamp(k, 0, 1); return k * k * (3 - 2 * k); }
    private static Point P(double x, double y) => new(x, y);

    /// <summary>Mulberry32, igual que en el .js: de acá sale la composición.</summary>
    private sealed class Rng(uint seed)
    {
        private uint _s = seed;
        public double Next()
        {
            unchecked
            {
                _s += 0x6D2B79F5;
                uint t = (_s ^ (_s >> 15)) * (1 | _s);
                t = (t + (t ^ (t >> 7)) * (61 | t)) ^ t;
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }
        public double Next(double a, double b) => a + Next() * (b - a);
    }

    private static void PathOf(Lienzo c, ReadOnlySpan<Point> p, bool close = true)
    {
        c.beginPath();
        c.moveTo(p[0].X, p[0].Y);
        for (int i = 1; i < p.Length; i++) c.lineTo(p[i].X, p[i].Y);
        if (close) c.closePath();
    }

    private static void Poly(Lienzo c, ReadOnlySpan<Point> p, Estilo f) { PathOf(c, p); c.fillStyle = f; c.fill(); }

    private static void Line(Lienzo c, ReadOnlySpan<Point> p, Estilo col, double lw)
    {
        PathOf(c, p, false);
        c.strokeStyle = col; c.lineWidth = lw; c.stroke();
    }

    private static void Oval(Lienzo c, double x, double y, double rx, double ry, Estilo f)
    {
        c.beginPath(); c.ellipse(x, y, Math.Max(.1, rx), Math.Max(.1, ry), 0, 0, TAU); c.fillStyle = f; c.fill();
    }

    private static Trazado Shape(ReadOnlySpan<Point> p, bool close = true)
    {
        var t = new Trazado();
        t.moveTo(p[0].X, p[0].Y);
        for (int i = 1; i < p.Length; i++) t.lineTo(p[i].X, p[i].Y);
        if (close) t.closePath();
        return t;
    }

    /// <summary>Degradado vertical con paradas repartidas por igual.</summary>
    private static Degradado Vertical(double y0, double y1, params string[] stops)
    {
        var g = new Degradado(0, y0, 0, y1);
        for (int i = 0; i < stops.Length; i++) g.addColorStop(i / (stops.Length - 1.0), stops[i]);
        return g;
    }

    // ---------- relieve ----------
    // línea de agua y altura de la pared (más lejos y baja a la izquierda)
    private double UOf(double x) => Math.Clamp((x - W * .3) / (W * .7), 0, 1.1);
    private double BaseY(double x) => (518 + 50 * Math.Pow(UOf(x), .8)) * S;
    private double Hgt(double x) => (78 + 104 * Sm(UOf(x) * 1.7)) * S;

    private static readonly double[] HillF = { 0, .08, .17, .26, .34, .42, .5 };
    private static readonly double[] HillH = { 600, 612, 650, 668, 722, 770, 800 };

    private double HillY(double x)
    {
        double f = x / W;
        for (int i = 1; i < HillF.Length; i++)
            if (f <= HillF[i]) return Lerp(HillH[i - 1], HillH[i], (f - HillF[i - 1]) / (HillF[i] - HillF[i - 1])) * S;
        return 800 * S;
    }

    private double DeckY(double x) => (728 - (x / W - .1) * 70) * S;

    // ---------- capa fija ----------
    public void Still(Lienzo c, double w, double h)
    {
        c.fillStyle = Vertical(0, 480 * S, "#5ea9dd", "#98cbea", "#dceff7", "#f2f8f7"); c.fillRect(0, 0, w, h);
        var g = c.createRadialGradient(W * .12, 40 * S, 0, W * .12, 40 * S, 420 * S);
        g.addColorStop(0, "rgba(255,248,224,.85)"); g.addColorStop(1, "rgba(255,248,224,0)");
        c.fillStyle = g; c.fillRect(0, 0, w, h);
        PaintRanges(c, w);
        PaintGlacierSurface(c);
        PaintLake(c, PaintCoast(c));
        PaintWall(c);
        PaintHole(c);
        PaintForeground(c);
    }

    // cordillera lejana y cercana: pares (x en anchos, y)
    private static readonly double[] FarRange = { -.02, 330, .08, 245, .16, 305, .27, 205, .33, 275, .43, 220, .5, 290, .58, 255, .66, 285, .74, 165, .79, 250, .85, 195, .92, 270, .98, 210, 1.04, 280 };
    private static readonly double[] NearRange = { -.02, 365, .1, 340, .2, 395, .33, 310, .4, 275, .46, 330, .52, 195, .56, 265, .6, 300, .645, 310, .7, 225, .745, 290, .8, 315, .89, 150, .93, 230, .96, 215, 1.04, 320 };

    private void PaintRanges(Lienzo c, double w)
    {
        PaintMountain(c, FarRange, "#9fb4d0", "rgba(92,112,160,.35)", "#eef7fd", .34, 9, 480);
        c.fillStyle = Vertical(250 * S, 430 * S, "rgba(220,239,247,0)", "rgba(220,239,247,.65)"); c.fillRect(0, 250 * S, w, 230 * S);
        PaintMountain(c, NearRange, "#716f91", "rgba(52,46,88,.45)", "#f8fcff", .26, 44, 520);
        c.fillStyle = Vertical(320 * S, 500 * S, "rgba(200,228,244,0)", "rgba(200,228,244,.6)"); c.fillRect(0, 320 * S, w, 190 * S);
    }

    private void PaintMountain(Lienzo c, double[] pts, string rock, string shade, string snowCol, double snowK, uint seed, double floor)
    {
        var R = new Rng(seed);
        int count = pts.Length / 2;
        var all = new List<Point> { default };
        for (int i = 0; i < count - 1; i++)
        {
            double ax = pts[i * 2], ay = pts[i * 2 + 1], bx = pts[i * 2 + 2], by = pts[i * 2 + 3];
            for (int j = 0; j < 6; j++)
            {
                double f = j / 6.0;
                all.Add(P(Lerp(ax, bx, f) * W, (Lerp(ay, by, f) + (j > 0 ? R.Next(-9, 9) : 0)) * S));
            }
        }
        all.Add(P(pts[^2] * W, pts[^1] * S));
        all[0] = P(all[1].X, floor * S);
        all.Add(P(pts[^2] * W, floor * S));
        var outline = all.ToArray();
        Poly(c, outline, rock);
        c.save(); PathOf(c, outline); c.clip();
        for (int p = 1; p < count - 1; p++)
        {
            double px = pts[p * 2], py = pts[p * 2 + 1];
            if (py > pts[p * 2 - 1] || py > pts[p * 2 + 3]) continue;   // solo las cumbres
            PaintPeak(c, R, px * W, py * S, (floor - py) * S, shade, snowCol, snowK);
        }
        c.restore();
    }

    private void PaintPeak(Lienzo c, Rng R, double x, double y, double d, string shade, string snowCol, double snowK)
    {
        // ladera en sombra
        Poly(c, [P(x, y), P(x + 18 * S, y + d * .25), P(x + 8 * S, y + d * .45), P(x + 45 * S, y + d * .75), P(x + 40 * S, y + d), P(x + d * 1.3, y + d)], shade);
        // nieve con lenguas
        double sn = d * snowK;
        const int n = 11;
        var q = new Point[n + 2];
        q[0] = P(x, y - 8 * S);
        for (int i = 0; i <= n; i++)
        {
            double f = i / (double)n, sx = x + Lerp(sn * 1.5, -sn * 1.5, f);
            double qx = sx + R.Next(-5, 5) * S;
            q[i + 1] = P(qx, y + sn * (i % 2 == 1 ? R.Next(.8, 1.6) : R.Next(.25, .7)));
        }
        Poly(c, q, snowCol);
        Poly(c, [P(x, y), P(x + 7 * S, y + sn * .45), P(x + 2 * S, y + sn * .7), P(x + sn * .55, y + sn * 1.25), P(x + sn * .5, y + sn * .65), P(x + sn * 1.2, y + sn * .9), P(x + sn * .6, y + sn * .35)], "rgba(120,165,205,.55)");
        for (int i = 0; i < 9; i++)
        {
            double gx = x + R.Next(-1.4, 1.4) * sn, gy = y + R.Next(.8, 2.1) * sn, l = R.Next(12, 38) * S;
            double a = R.Next(-16, 16) * S, b = R.Next(2, 5) * S;
            Poly(c, [P(gx, gy), P(gx + a, gy + l), P(gx + b, gy + l * .3)], snowCol);
            double e = R.Next(-30, 30) * S, f = R.Next(-40, 40) * S;
            Line(c, [P(gx + e, gy), P(gx + f, gy + l * 1.5)], "rgba(60,60,100,.18)", 1.5 * S);
        }
    }

    private Point[] XY(params double[] a)
    {
        var r = new Point[a.Length / 2];
        for (int i = 0; i < r.Length; i++) r[i] = P(a[i * 2] * W, a[i * 2 + 1] * S);
        return r;
    }

    private void PaintGlacierSurface(Lienzo c)
    {
        var R = new Rng(5);
        var tongue = XY(.3, 520, .3, 468, .4, 424, .5, 392, .545, 364, .57, 344, .62, 334, .685, 326, .715, 314, .712, 300, .728, 290, .756, 292, .775, 306, .83, 322, .815, 342, .755, 356, .745, 368, .8, 380, .9, 386, 1.03, 372, 1.03, 545);
        Poly(c, tongue, Vertical(290 * S, 480 * S, "#d3e8f5", "#eefaff", "#c3e6f7", "#7fc0e3"));
        c.save(); PathOf(c, tongue); c.clip();
        // líneas de flujo en S
        for (int i = 0; i < 9; i++)
        {
            double o = (i - 4) / 4.0;
            c.beginPath(); c.moveTo(W * (.742 + o * .012), 290 * S);
            c.bezierCurveTo(W * (.79 + o * .03), 335 * S, W * (.54 + o * .06), 345 * S, W * (.68 + o * .34), 470 * S);
            c.strokeStyle = i % 3 == 1 ? "rgba(105,125,160,.34)" : "rgba(70,140,195,.25)"; c.lineWidth = (1 + i % 3) * S; c.stroke();
        }
        // hileras de agujas cada vez más chicas
        for (int row = 0; row < 11; row++)
        {
            double f = row / 10.0, y = (300 + 130 * Math.Pow(f, 1.3)) * S, sz = (2.5 + 19 * f) * S;
            for (double x = W * .3 + R.Next(0, 20) * S; x < W + 30; x += sz * R.Next(.5, 1.7))
            {
                double h = sz * R.Next(.4, 1.35), yy = y + R.Next(-.7, .7) * sz, w = sz * R.Next(.55, 1.3), ax = x + w * R.Next(.25, .7);
                Poly(c, [P(x, yy), P(x + w * .2, yy - h * .55), P(ax, yy - h), P(x + w, yy - h * .25), P(x + w * 1.15, yy)], "#f4fcff");
                Poly(c, [P(ax, yy - h), P(x + w, yy - h * .25), P(x + w * 1.15, yy), P(ax + w * .05, yy)], f < .4 ? "#a9d0e9" : "#72b8e0");
                if (R.Next() < .22)
                {
                    double a = R.Next(1, 2.4), b = R.Next(0, 5) * S;
                    Line(c, [P(x, yy + 2 * S), P(x + w * a, yy + b)], f < .4 ? "rgba(60,130,190,.4)" : "rgba(20,100,165,.6)", (.7 + 1.6 * f) * S);
                }
            }
        }
        Poly(c, tongue, Vertical(290 * S, 400 * S, "rgba(200,228,245,.7)", "rgba(210,234,248,.2)", "rgba(220,240,250,0)"));
        c.restore();
        // laderas oscuras que encajonan el hielo
        var r2 = new Rng(17);
        PaintSpur(c, r2, XY(.27, 485, .3, 405, .36, 340, .405, 318, .44, 334, .49, 312, .535, 340, .58, 346, .555, 366, .51, 393, .41, 428, .32, 468));
        PaintSpur(c, r2, XY(1.03, 270, .95, 292, .905, 312, .875, 308, .84, 320, .82, 334, .79, 350, .766, 362, .8, 374, .85, 382, .9, 392, .96, 384, 1.03, 392));
    }

    private void PaintSpur(Lienzo c, Rng R, Point[] pts)
    {
        var q = new Point[pts.Length * 4];
        for (int i = 0, n = 0; i < pts.Length; i++)
        {
            Point a = pts[i], b = pts[(i + 1) % pts.Length];
            q[n++] = a;
            for (int j = 1; j < 4; j++)
            {
                double x = Lerp(a.X, b.X, j / 4.0) + R.Next(-4, 4) * S;
                q[n++] = P(x, Lerp(a.Y, b.Y, j / 4.0) + R.Next(-4, 4) * S);
            }
        }
        Poly(c, q, Vertical(290 * S, 450 * S, "#4f4b73", "#605f7e", "#858aa6"));
        c.save(); PathOf(c, q); c.clip();
        double x0 = pts.Min(p => p.X), x1 = pts.Max(p => p.X);
        for (int i = 0; i < 46; i++)
        {
            double x = R.Next(x0, x1), y = R.Next(300, 440) * S, l = R.Next(12, 34) * S;
            if (i % 3 != 0) Poly(c, [P(x, y), P(x - l * .5, y + l), P(x + R.Next(0, 4) * S, y + l * .45)], "rgba(244,250,255,.85)");
            else Poly(c, [P(x, y), P(x + l * 1.2, y + l * 1.3), P(x, y + l * 1.1)], "rgba(40,36,76,.4)");
        }
        Poly(c, q, Vertical(320 * S, 420 * S, "rgba(190,222,242,0)", "rgba(190,222,242,.42)"));
        c.restore();
    }

    private static readonly string[] CoastDots = { "#a75a3d", "#bd7a3c", "#a88a46", "#54684f", "#44584f", "#8c4a3c" };

    /// <summary>Costa boscosa del otro lado del lago.</summary>
    private Rng PaintCoast(Lienzo c)
    {
        var R = new Rng(88);
        double Cy(double f) => (432 + 80 * Sm(f / .34) + Math.Sin(f * 40) * 5) * S;
        var coast = new List<Point> { P(0, 530 * S) };
        for (double f = 0; f <= .34; f += .012) coast.Add(P(f * W, Cy(f) + R.Next(-4, 4) * S));
        coast.Add(P(W * .355, 524 * S));
        var shape = coast.ToArray();
        Poly(c, shape, Vertical(430 * S, 525 * S, "#7b7688", "#6d6a68", "#4c5558"));
        for (int i = 0; i < 520; i++)
        {
            double f = R.Next(0, .34), y = Lerp(Cy(f) + 6 * S, 520 * S, Math.Pow(R.Next(), .8));
            double rx = R.Next(2, 5) * S;
            Oval(c, f * W, y, rx, R.Next(2.5, 6) * S, CoastDots[i % 6]);
        }
        for (double f = .02; f < .33; f += .05)
        {
            double y = Cy(f);
            Poly(c, [P(f * W, y + 2 * S), P((f + .022) * W, y + 34 * S), P((f + .012) * W, y + 52 * S), P((f + .055) * W, 522 * S), P((f + .02) * W, 522 * S), P((f - .004) * W, y + 40 * S)], "rgba(40,52,82,.28)");
        }
        for (int i = 0; i < 70; i++)
        {
            double x = R.Next(0, .345) * W, y = R.Next(505, 519) * S, th = R.Next(6, 14) * S;
            Poly(c, [P(x - th * .28, y), P(x, y - th), P(x + th * .28, y)], "#3f5358");
        }
        Poly(c, shape, "rgba(175,210,232,.25)");
        Line(c, [P(0, 519 * S), P(W * .355, 521 * S)], "rgba(214,226,224,.8)", 3 * S);
        return R;   // el reflejo del lago sigue la misma serie de azar
    }

    private static readonly string[] Reflections = { "#e4f7fb", "#b5e3ee", "#62b0cd" };

    private void PaintLake(Lienzo c, Rng R)
    {
        var shore = new List<Point> { P(0, 517 * S), P(W * .3, 518 * S) };
        for (double x = W * .3; x <= W + 20; x += 40 * S) shore.Add(P(x, BaseY(x)));
        shore.Add(P(W + 20, BaseY(W))); shore.Add(P(W + 20, H)); shore.Add(P(0, H));
        var shape = shore.ToArray();
        Poly(c, shape, Vertical(515 * S, H, "#a6dde0", "#72c3cc", "#5fb7c4", "#3b8fa6", "#2b748f"));
        // reflejo partido
        c.save(); PathOf(c, shape); c.clip();
        c.globalAlpha = .5;
        Point Mirror(Point p) => P(p.X, BaseY(p.X) + (BaseY(p.X) - p.Y) * .62);
        foreach (var q in _wall.Main)
        {
            Poly(c, q.Out.Select(Mirror).ToArray(), Reflections[q.Tone]);
            Line(c, q.Ridge.Select(Mirror).ToArray(), "#3f93b8", 2 * S);
        }
        c.globalAlpha = 1;
        for (int i = 0; i < 260; i++)
        {
            double x = R.Next(W * .26, W), d = Math.Pow(R.Next(), .8) * 140, y = BaseY(x) + (6 + d) * S, l = R.Next(10, 50) * S;
            Oval(c, x, y, l, (1 + d * .02) * S, i % 3 != 0 ? "rgba(78,166,185,.75)" : "rgba(190,233,238,.6)");
        }
        c.restore();
    }

    // ---------- primer plano: ladera, lengas, pasarela y gente ----------
    private static readonly string[] Bushes = { "#96492a", "#a67a30", "#6d5a2a", "#7d3426", "#8d6330" };
    private static readonly string[][] LeafColors =
    {
        new[] { "#8f2e24", "#c8452b", "#e8723a" }, new[] { "#a9491f", "#dc6e28", "#f29a3e" },
        new[] { "#976a1d", "#c8912b", "#eab84a" }, new[] { "#6d2a2c", "#a63a30", "#cf5636" },
    };

    private void PaintForeground(Lienzo c)
    {
        var R = new Rng(311);
        PaintHill(c, R);
        PaintForest(c, R);
        PaintBoardwalk(c);
    }

    private void PaintHill(Lienzo c, Rng R)
    {
        var hill = new List<Point> { P(0, H) };
        for (double x = 0; x <= W * .43; x += 18 * S) hill.Add(P(x, HillY(x) + R.Next(-4, 4) * S));
        hill.Add(P(W * .45, H));
        Poly(c, hill.ToArray(), Vertical(600 * S, H, "#8a6a35", "#5d4527", "#2f261d"));
        for (int i = 0; i < 230; i++)
        {
            double x = R.Next(0, W * .42), y = HillY(x) + R.Next(4, 150) * S;
            if (y >= H) continue;
            double rx = R.Next(2, 7) * S;
            Oval(c, x, y, rx, R.Next(1, 3) * S, Bushes[i % 5]);
        }
        for (int i = 0; i < 16; i++)
        {
            double x = R.Next(0, W * .41), y = Math.Min(H - 4 * S, HillY(x) + R.Next(20, 140) * S), r = R.Next(8, 24) * S;
            Poly(c, [P(x - r, y), P(x - r * .6, y - r * .55), P(x + r * .1, y - r * .72), P(x + r * .8, y - r * .35), P(x + r, y)], "#6f6a70");
            Poly(c, [P(x - r * .6, y - r * .55), P(x + r * .1, y - r * .72), P(x + r * .25, y - r * .4), P(x - r * .5, y - r * .2)], "#938c8e");
        }
        for (int i = 0; i < 90; i++)
        {
            double x = R.Next(0, W * .43), y = HillY(x) + R.Next(6, 130) * S;
            c.beginPath();
            for (int j = -3; j <= 3; j++) { c.moveTo(x, y); c.quadraticCurveTo(x + j * 2 * S, y - 10 * S, x + j * 4.5 * S, y - R.Next(7, 15) * S); }
            c.strokeStyle = i % 2 != 0 ? "#c2a052" : "#8f7a3c"; c.lineWidth = 1.2 * S; c.stroke();
        }
    }

    /// <summary>Bosque de lengas.</summary>
    private void PaintForest(Lienzo c, Rng R)
    {
        var trees = new List<(double X, double Y, double H)>();
        for (int i = 0; i < 46; i++)
        {
            double x = R.Next(-10, W * .33), y = HillY(x) + R.Next(4, 44) * S;
            trees.Add((x, y, R.Next(34, 78) * S * (1 - x / W)));
        }
        foreach (var (x, y, h) in trees.OrderBy(t => t.Y)) PaintTree(c, R, x, y, h * 1.15);
    }

    private void PaintTree(Lienzo c, Rng R, double x, double y, double h)
    {
        var colors = LeafColors[(int)(R.Next() * 4)];
        double a = R.Next(-3, 3) * S, b = R.Next(-6, 6) * S;
        Line(c, [P(x, y), P(x + a, y - h * .5), P(x + b, y - h * .8)], "#4a3128", h * .06);
        Line(c, [P(x, y - h * .35), P(x - h * .2, y - h * .6)], "#4a3128", h * .03);
        for (int l = 0; l < 3; l++)
            for (int i = 0; i < 26; i++)
            {
                double f = R.Next(), yy = y - h * (.28 + .72 * f), sp = h * .34 * Math.Sin((.12 + f * .86) * Math.PI);
                double ox = x + R.Next(-1, 1) * sp + (l - 1) * -2 * S, rx = h * R.Next(.035, .085) * (1 - l * .2);
                Oval(c, ox, yy - l * 2 * S + 3 * S, rx, h * R.Next(.022, .045), colors[l]);
            }
    }

    private void PaintBoardwalk(Lienzo c)
    {
        double x0 = W * .125, x1 = W * .448;
        for (double x = x0 + 14 * S; x < x1; x += 58 * S)
        {
            c.fillStyle = "#3d2a1d"; c.fillRect(x, DeckY(x), 7 * S, H - DeckY(x));
            Line(c, [P(x + 3 * S, DeckY(x) + 12 * S), P(x + 40 * S, DeckY(x) + 46 * S)], "#3d2a1d", 4 * S);
        }
        void Rail(double off, string col, string post)
        {
            for (double x = x0; x <= x1; x += 29 * S) Line(c, [P(x, DeckY(x) + off * S), P(x, DeckY(x) + (off - 30) * S)], post, 3 * S);
            Line(c, [P(x0, DeckY(x0) + (off - 30) * S), P(x1, DeckY(x1) + (off - 30) * S)], col, 5 * S);
            Line(c, [P(x0, DeckY(x0) + (off - 16) * S), P(x1, DeckY(x1) + (off - 16) * S)], col, 2 * S);
        }
        Rail(-4, "#8d6440", "#6e4c31");
        Poly(c, [P(x0, DeckY(x0) - 5 * S), P(x1, DeckY(x1) - 5 * S), P(x1 + 8 * S, DeckY(x1) + 9 * S), P(x0, DeckY(x0) + 12 * S)], "#b9895a");
        for (double x = x0; x < x1; x += 13 * S) Line(c, [P(x, DeckY(x) - 5 * S), P(x + 6 * S, DeckY(x) + 11 * S)], "#80582f", 1.2 * S);
        Line(c, [P(x0, DeckY(x0) + 13 * S), P(x1 + 8 * S, DeckY(x1) + 10 * S)], "#5a3d27", 6 * S);
        void At(double f, double k, string coat, string dark, bool photo = false) => PaintPerson(c, W * f, DeckY(W * f) + 3 * S, k, coat, dark, photo);
        At(.25, 1.12, "#e8b032", "#a9761a");
        At(.282, .86, "#2f8f8a", "#1c5c59");
        At(.385, 1.15, "#d8402c", "#8c231b", true);
        At(.214, 1.08, "#3a5f9e", "#24406e");
        Rail(10, "#a2774d", "#7a5436");
    }

    private void PaintPerson(Lienzo c, double x, double y, double k, string coat, string dark, bool photo)
    {
        double s = S * k;
        Oval(c, x + 4 * s, y, 15 * s, 3 * s, "rgba(40,20,10,.28)");
        Line(c, [P(x - 4 * s, y - 24 * s), P(x - 6 * s, y - 2 * s)], "#243447", 6 * s);
        Line(c, [P(x + 4 * s, y - 24 * s), P(x + 6 * s, y - 2 * s)], "#1b2938", 6 * s);
        Oval(c, x - 5 * s, y - s, 5 * s, 2.5 * s, "#15202b"); Oval(c, x + 8 * s, y - s, 5 * s, 2.5 * s, "#15202b");
        Poly(c, [P(x - 11 * s, y - 22 * s), P(x - 9 * s, y - 44 * s), P(x - 4 * s, y - 49 * s), P(x + 5 * s, y - 49 * s), P(x + 10 * s, y - 43 * s), P(x + 11 * s, y - 22 * s)], coat);
        Poly(c, [P(x + 2 * s, y - 49 * s), P(x + 10 * s, y - 43 * s), P(x + 11 * s, y - 22 * s), P(x + 3 * s, y - 22 * s)], dark);
        Oval(c, x, y - 55 * s, 7 * s, 7.5 * s, "#c98f6c");
        c.beginPath(); c.arc(x, y - 56 * s, 7.6 * s, Math.PI * .85, Math.PI * 2.15); c.fillStyle = dark; c.fill();
        Oval(c, x, y - 64 * s, 2.5 * s, 2.5 * s, coat);
        if (photo)
        {
            Line(c, [P(x - 6 * s, y - 42 * s), P(x + 6 * s, y - 39 * s), P(x + 14 * s, y - 52 * s)], dark, 5 * s);
            Line(c, [P(x + 4 * s, y - 43 * s), P(x + 13 * s, y - 40 * s), P(x + 18 * s, y - 52 * s)], coat, 5 * s);
            c.fillStyle = "#10161d"; c.fillRect(x + 10 * s, y - 60 * s, 12 * s, 9 * s);
            Oval(c, x + 22 * s, y - 55.5 * s, 2.5 * s, 3 * s, "#3b4b5c");
        }
        else
        {
            Line(c, [P(x - 8 * s, y - 42 * s), P(x - 12 * s, y - 30 * s), P(x - 8 * s, y - 27 * s)], coat, 5 * s);
            Line(c, [P(x + 8 * s, y - 42 * s), P(x + 15 * s, y - 33 * s), P(x + 19 * s, y - 34 * s)], dark, 5 * s);
        }
    }
}
