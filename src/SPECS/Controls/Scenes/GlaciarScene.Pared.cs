using System.Windows;

namespace Specs.Controls;

// La pared de columnas de hielo y el bloque que se desprende.
internal sealed partial class GlaciarScene
{
    // ---------- pared de hielo ----------
    private sealed class Column
    {
        public double X0, X1, B0, B1, H;
        public Point[] Top = null!, Out = null!, Ridge = null!;
        public int M, Tone;
    }

    private sealed record Cave(double X, double Width, double Height);
    private sealed record Wall(List<Column> Back, List<Column> Main, List<Column> Front, List<Cave> Caves, List<Column> Recess, List<Column> Juts);

    /// <summary>Una columna de hielo: dos caras separadas por una arista quebrada.</summary>
    private Column MakeColumn(Rng R, double x0, double x1, double k, int tone)
    {
        double b0 = BaseY(x0) + 2 * S, b1 = BaseY(x1) + 2 * S, h = Hgt((x0 + x1) / 2) * k, w = x1 - x0;
        double lean = R.Next(-9, 9) * S;
        int n = 2 + (int)(R.Next() * 3);
        var top = new Point[n + 1];
        for (int i = 0; i <= n; i++)
        {
            double f = i / (double)n;
            double x = x0 + w * f + lean + (i > 0 && i < n ? R.Next(-.12, .12) * w : 0);
            double y = Lerp(b0, b1, f) - h * (i == 0 || i == n ? R.Next(.76, .94) : R.Next(.82, 1.13));
            top[i] = P(x, y);
        }
        var o = new Point[n + 5];
        o[0] = P(x0 - 2 * S, b0);
        o[1] = P(x0 + lean * .5 - R.Next(0, 4) * S, Lerp(b0, top[0].Y, .5));
        top.CopyTo(o, 2);
        o[n + 3] = P(x1 + lean * .4 + R.Next(0, 4) * S, Lerp(b1, top[n].Y, .45));
        o[n + 4] = P(x1 + 2 * S, b1);
        int m = 1 + (int)(R.Next() * (n - 1));
        var a = top[m];
        double fx = x0 + w * R.Next(.3, .75);
        double r1 = R.Next(-6, 6) * S, r2 = R.Next(-7, 7) * S;
        Point[] ridge = [a, P(Lerp(a.X, fx, .3) + r1, Lerp(a.Y, b0, .32)), P(Lerp(a.X, fx, .7) + r2, Lerp(a.Y, b0, .66)), P(fx, Lerp(b0, b1, .5))];
        return new Column { X0 = x0, X1 = x1, B0 = b0, B1 = b1, H = h, Top = top, Out = o, Ridge = ridge, M = m, Tone = tone };
    }

    private Wall BuildWall()
    {
        var R = new Rng(71);
        double x0 = W * .3, end = W + 50 * S;
        var wall = new Wall(new(), new(), new(), new(), new(), new());
        for (double x = x0 + 30 * S; x < end;)
        {
            double w = R.Next(18, 44) * S;
            double k = R.Next(.84, 1.1) + .12 * Math.Sin(x / (53 * S));
            wall.Back.Add(MakeColumn(R, x, x + w * 1.35, k, R.Next() < .6 ? 1 : 0));
            x += w;
        }
        double bx0 = W * .565, bx1 = bx0 + 144 * S;
        int prev = 1;
        for (double x = x0; x < end;)
        {
            double w = R.Next() < .25 ? R.Next(52, 82) * S : R.Next(20, 48) * S;
            if (x < bx0 && x + w > bx0 - 14 * S) w = bx0 - x;
            if (w < 8 * S) w = 8 * S;
            bool inNotch = x >= bx0 - 1 && x < bx1 - 8 * S;
            if (inNotch) w = bx1 - x;
            int tone = (int)(R.Next() * 3);
            if (tone == prev) tone = (tone + 1) % 3;
            prev = tone;
            double u = UOf(x), swell = .14 * Math.Sin(x / (71 * S)) + .09 * Math.Sin(x / (29 * S) + 2), k = .16;
            if (!inNotch)
            {
                double baseK = R.Next(.66, 1.04) + swell;
                k = Math.Clamp(baseK + (R.Next() < .14 ? .2 : 0), .55, 1.22) * (u < .08 ? .55 + u * 5.6 : 1);
            }
            wall.Main.Add(MakeColumn(R, x, x + w, k, inNotch ? 1 : tone));
            x += w;
        }
        // entrantes en sombra y salientes anchos
        foreach (var (f, w, k) in new[] { (.47, 62.0, .8), (.755, 74, .86), (.885, 56, .74) })
            wall.Recess.Add(MakeColumn(R, W * f, W * f + w * S, k, 2));
        foreach (var (f, w, k, tone, dy) in new[] { (.405, 96.0, .8, 0, 11.0), (.79, 118, 1.04, 0, 15), (.925, 90, .9, 1, 12) })
        {
            var q = MakeColumn(R, W * f, W * f + w * S, k, tone);
            q.B0 += dy * S; q.B1 += dy * S;
            q.Out[0].Y = q.B0; q.Out[^1].Y = q.B1;
            q.Ridge[3].Y += dy * S;
            wall.Juts.Add(q);
        }
        for (double x = x0 + 40 * S; x < end;)
        {
            double w = R.Next(18, 46) * S;
            if (x + w < bx0 - 30 * S || x > bx1 + 30 * S)
            {
                double k = R.Next(.2, .5);
                wall.Front.Add(MakeColumn(R, x, x + w, k, R.Next() < .65 ? 0 : 1));
            }
            x += w + R.Next(40, 120) * S;
        }
        foreach (double f in new[] { .39, .5, .69, .815, .925 })
        {
            double w = R.Next(14, 30) * S;
            wall.Caves.Add(new Cave(W * f, w, R.Next(12, 28) * S));
        }
        return wall;
    }

    private static readonly string[][] Tones =
    {
        new[] { "#ffffff", "#e2f5fc", "#a5dbf1", "#c4e8f7", "#72bfe4", "#3b93c8" },
        new[] { "#f1fbff", "#c2e7f7", "#7cc3e6", "#93d0ee", "#47a1d4", "#1f74b3" },
        new[] { "#cdebf8", "#8accec", "#4aa3d5", "#55abdb", "#2383c2", "#0f5796" },
    };

    private void PaintColumn(Lienzo c, Column q, Rng R, bool detail)
    {
        var t = Tones[q.Tone];
        double top = q.Top.Min(p => p.Y), bot = Math.Max(q.B0, q.B1);
        Poly(c, q.Out, Vertical(top, bot, t[3], t[4], t[5]));
        // cara iluminada (izquierda de la arista)
        Point[] lit = [q.Out[0], q.Out[1], .. q.Top[..(q.M + 1)], .. q.Ridge[1..]];
        Poly(c, lit, Vertical(top, bot, t[0], t[1], t[2]));
        if (!detail) return;
        double w = q.X1 - q.X0;
        Line(c, q.Ridge, "rgba(255,255,255,.85)", 1.3 * S);
        PaintCrevasses(c, q, R, top, w);
        // facetas y estrías
        for (int i = 0; i < 4; i++)
        {
            double x = q.X0 + w * R.Next(.05, .85), y = Lerp(q.B0, top, R.Next(.15, .8)), fw = R.Next(5, 14) * S, fh = R.Next(9, 30) * S;
            double a = R.Next(.1, .4), b = R.Next(.2, .7);
            Poly(c, [P(x, y), P(x + fw, y + fh * a), P(x + fw * b, y + fh)], R.Next() < .5 ? "rgba(255,255,255,.34)" : "rgba(24,110,175,.24)");
        }
        for (int i = 0; i < 5; i++)
        {
            double x = q.X0 + w * R.Next(.05, .95), y = Lerp(q.B0, top, R.Next(.1, .75)), l = R.Next(8, 36) * S;
            double dx = R.Next(-3, 3) * S;
            var col = R.Next() < .5 ? "rgba(255,255,255,.55)" : "rgba(20,95,160,.3)";
            Line(c, [P(x, y), P(x + dx, y + l)], col, R.Next(.6, 1.5) * S);
        }
        if (R.Next() < .6)
        {
            double y = Lerp(q.B0, top, R.Next(.3, .6));
            double a = R.Next(-5, 3) * S, b = R.Next(-2, 8) * S;
            Line(c, [P(q.X0, y), P(q.X0 + w * .4, y + a), P(q.X0 + w * .9, y + b)], "rgba(30,110,170,.3)", 1.2 * S);
        }
    }

    /// <summary>Grietas verticales profundas.</summary>
    private void PaintCrevasses(Lienzo c, Column q, Rng R, double top, double w)
    {
        int ng = R.Next() < .75 ? 1 + (int)(R.Next() * 2) : 0;
        for (int i = 0; i < ng; i++)
        {
            double x = q.X0 + w * R.Next(.15, .9), y = Lerp(q.B0, top, R.Next(.45, .85)), len = q.H * R.Next(.25, .6), d = R.Next(2, 5) * S, sk = R.Next(-7, 7) * S;
            Poly(c, [P(x, y), P(x + d * .7 + sk * .4, y + len * .35), P(x + sk, y + len), P(x - d * .4 + sk * .5, y + len * .55), P(x - d * .5, y + len * .2)],
                Vertical(y, y + len, "#2a86c4", "#0b4a86", "#2a86c4"));
            Line(c, [P(x - 1.5 * S, y), P(x - d * .6 - 1.5 * S, y + len * .22), P(x - d * .5 + sk * .5 - S, y + len * .55)], "rgba(255,255,255,.7)", S);
        }
    }

    // ---------- bloque que se desprende ----------
    private sealed record Chip(Trazado Shape, bool Lit);
    private sealed record Chunk(double X, double Y, double R, double T0, double Vx, double Spin, Trazado Ice, Trazado Shade);
    private sealed class Block
    {
        public double X0, X1, B, H, Cx;
        public Point[] Hole = null!;
        public Point[][] Cracks = null!;
        public (Trazado Shape, int Tone)[] Faces = null!;
        public Trazado Out = null!, Rim = null!;
        public Trazado[] Edges = null!, Slits = null!, SlitLights = null!;
        public readonly List<Chip> Chips = new();
        public readonly List<Chunk> Chunks = new();
        public Degradado[] Grads = null!;
    }

    private static readonly double[] BlockOut = { .02, .08, -.03, .4, .02, .66, 0, .9, .07, 1.05, .13, .91, .2, .96, .29, 1.2, .37, .99, .45, 1.04, .52, .9, .62, 1.13, .7, 1, .76, 1.08, .85, .86, .93, .94, 1.01, .74, .98, .45, 1.03, .26, .97, .06, .74, .11, .5, .04, .26, .1 };
    // caras iluminadas y en sombra (con su tono)
    private static readonly (int Tone, double[] P)[] BlockFaces =
    {
        (0, new[] { .02, .08, -.03, .4, .02, .66, 0, .9, .07, 1.05, .13, .91, .11, .6, .15, .35, .12, .08 }),
        (2, new[] { .13, .91, .2, .96, .29, 1.2, .3, .84, .25, .55, .29, .3, .22, .09, .12, .08, .15, .35, .11, .6 }),
        (1, new[] { .29, 1.2, .37, .99, .45, 1.04, .52, .9, .47, .66, .5, .42, .44, .06, .22, .09, .29, .3, .25, .55, .3, .84 }),
        (3, new[] { .52, .9, .62, 1.13, .6, .78, .66, .52, .61, .28, .64, .08, .5, .04, .44, .06, .5, .42, .47, .66 }),
        (0, new[] { .62, 1.13, .7, 1, .76, 1.08, .85, .86, .8, .62, .83, .36, .77, .11, .64, .08, .61, .28, .66, .52, .6, .78 }),
        (2, new[] { .85, .86, .93, .94, 1.01, .74, .98, .45, 1.03, .26, .97, .06, .9, .08, .93, .4, .87, .6 }),
    };
    private static readonly double[][] BlockSlits =
    {
        new[] { .135, .82, .155, .62, .14, .42, .12, .63 }, new[] { .475, .8, .5, .58, .485, .3, .455, .6 }, new[] { .83, .76, .855, .5, .825, .24, .81, .52 },
    };
    private static readonly double[][] BlockCracks =
    {
        new[] { .29, 1.02, .33, .78, .27, .56, .34, .36, .3, .12 }, new[] { .7, .98, .64, .74, .72, .5, .67, .3, .71, .1 }, new[] { .33, .78, .46, .68, .55, .72, .64, .74 },
    };
    private static readonly double[] BlockHole = { .03, .1, .01, .42, .06, .62, .04, .76, .13, .7, .2, .88, .28, .76, .38, .86, .47, .68, .57, .82, .66, .74, .74, .86, .83, .66, .91, .72, .97, .55, .96, .3, .95, .09, .74, .11, .5, .06, .26, .1 };

    private Block BuildBlock()
    {
        double x0 = W * .565 - 3 * S, x1 = x0 + 150 * S, b = BaseY(x0 + 75 * S), h = Hgt(x0 + 40 * S) * 1.04;
        Point At(double f, double k) => P(x0 + (x1 - x0) * f, b - h * k);
        Point[] Pts(double[] a)
        {
            var r = new Point[a.Length / 2];
            for (int i = 0; i < r.Length; i++) r[i] = At(a[i * 2], a[i * 2 + 1]);
            return r;
        }
        var outline = Pts(BlockOut);
        var faces = BlockFaces.Select(f => (Pts(f.P), f.Tone)).ToArray();
        var slits = BlockSlits.Select(Pts).ToArray();
        var k = new Block
        {
            X0 = x0, X1 = x1, B = b, H = h, Cx = x0 + 75 * S,
            Out = Shape(outline),
            Rim = Shape([.. outline, outline[0]], false),
            Faces = faces.Select(f => (Shape(f.Item1), f.Tone)).ToArray(),
            Edges = new[] { 0, 4 }.Select(i => Shape(faces[i].Item1[2..6], false)).ToArray(),
            Slits = slits.Select(q => Shape(q)).ToArray(),
            SlitLights = slits.Select(q => Shape([q[0], q[3], q[2]], false)).ToArray(),
            Cracks = BlockCracks.Select(Pts).ToArray(),
            Hole = Pts(BlockHole),
            Grads = new[]
            {
                Vertical(b - h * 1.15, b, "#ffffff", "#e2f5fc", "#8dceec"), Vertical(b - h * 1.15, b, "#eefaff", "#bfe4f6", "#58acd9"),
                Vertical(b - h * 1.15, b, "#aadcf3", "#55aada", "#1b70b1"), Vertical(b - h * 1.15, b, "#d9f1fb", "#93d0ee", "#2e8bc6"),
            },
        };
        var R = new Rng(23);
        for (int i = 0; i < 26; i++)
        {
            double f = R.Next(.04, .9), v = R.Next(.14, .84);
            var a = At(f, v);
            var p1 = P(a.X + R.Next(3, 9) * S, a.Y + R.Next(2, 10) * S);
            var p2 = P(a.X + R.Next(0, 5) * S, a.Y + R.Next(12, 30) * S);
            k.Chips.Add(new Chip(Shape([a, p1, p2]), R.Next() < .55));
        }
        for (int i = 0; i < 16; i++)
        {
            double x = x0 + R.Next(0, 1) * (x1 - x0), y = b - h * R.Next(.3, 1.05), r = R.Next(4, 13) * S, t0 = R.Next(1.15, 2.35), vx = R.Next(-45, 35) * S, spin = R.Next(-5, 5);
            k.Chunks.Add(new Chunk(x, y, r, t0, vx, spin,
                Shape([P(-r, -r * .3), P(-r * .2, -r), P(r * .9, -r * .4), P(r * .6, r * .7), P(-r * .5, r * .6)]),
                Shape([P(-r, -r * .3), P(-r * .5, r * .6), P(r * .6, r * .7), P(0, 0)])));
        }
        return k;
    }

    private void PaintBlock(Lienzo c, double cracked)
    {
        var k = _block;
        c.fillStyle = k.Grads[1]; c.fill(k.Out);
        foreach (var (shape, tone) in k.Faces) { c.fillStyle = k.Grads[tone]; c.fill(shape); }
        foreach (var q in k.Chips) { c.fillStyle = q.Lit ? "rgba(255,255,255,.4)" : "rgba(24,110,175,.26)"; c.fill(q.Shape); }
        for (int i = 0; i < k.Slits.Length; i++)
        {
            c.fillStyle = "#1e73b3"; c.fill(k.Slits[i]);
            c.strokeStyle = "rgba(255,255,255,.75)"; c.lineWidth = S; c.stroke(k.SlitLights[i]);
        }
        c.strokeStyle = "rgba(255,255,255,.9)"; c.lineWidth = 1.3 * S;
        foreach (var e in k.Edges) c.stroke(e);
        if (cracked <= 0) return;
        double done = Math.Min(cracked, 1);
        foreach (var q in k.Cracks)
        {
            // la grieta avanza: tramos completos más una fracción del siguiente
            double n = 1 + (q.Length - 1) * done;
            int full = (int)n;
            c.beginPath();
            c.moveTo(q[0].X, q[0].Y);
            for (int i = 1; i < full; i++) c.lineTo(q[i].X, q[i].Y);
            if (n % 1 != 0 && full < q.Length) c.lineTo(Lerp(q[full - 1].X, q[full].X, n % 1), Lerp(q[full - 1].Y, q[full].Y, n % 1));
            c.strokeStyle = "#0a4a85"; c.lineWidth = (1.2 + 2.4 * done) * S; c.stroke();
        }
    }

    private void PaintWall(Lienzo c)
    {
        var R = new Rng(402);
        foreach (var q in _wall.Back) { PaintColumn(c, q, R, false); Poly(c, q.Out, "rgba(190,225,245,.35)"); }
        foreach (var q in _wall.Main) PaintColumn(c, q, R, true);
        foreach (var q in _wall.Recess)
        {
            PaintColumn(c, q, R, true);
            Poly(c, q.Out, "rgba(8,74,134,.3)");
        }
        foreach (var q in _wall.Juts) PaintJut(c, q, R);
        foreach (var q in _wall.Front)
        {
            Poly(c, q.Out.Select(p => P(p.X + 9 * S, p.Y + 4 * S)).ToArray(), "rgba(12,80,140,.38)");
            PaintColumn(c, q, R, true);
        }
        // pie de la pared en azul intenso
        for (double x = W * .31; x < W + 20; x += 30 * S)
        {
            double y = BaseY(x);
            double a = R.Next(10, 30) * S, b = R.Next(4, 16) * S, d = R.Next(8, 24) * S;
            Poly(c, [P(x, y - a), P(x + 18 * S, y - b), P(x + 34 * S, y - d), P(x + 34 * S, y + 3 * S), P(x, y + 3 * S)], "rgba(20,112,180,.32)");
        }
        foreach (var v in _wall.Caves)
        {
            double y = BaseY(v.X) + 3 * S, vw = v.Width, vh = v.Height;
            Point[] a = [P(v.X - vw, y), P(v.X - vw * .75, y - vh * .6), P(v.X - vw * .2, y - vh * 1.05), P(v.X + vw * .3, y - vh * .8), P(v.X + vw * .55, y - vh * .9), P(v.X + vw, y)];
            Poly(c, a, Vertical(y - vh, y, "#2b8ccc", "#0d5590", "#07355f"));
            Line(c, a, "rgba(235,250,255,.9)", 2 * S);
            Oval(c, v.X, y - 2 * S, vw * .6, 3 * S, "rgba(80,190,215,.6)");
        }
    }

    private void PaintJut(Lienzo c, Column q, Rng R)
    {
        Poly(c, q.Out.Select(p => P(p.X + 18 * S, p.Y + 3 * S)).ToArray(), "rgba(10,72,132,.46)");
        PaintColumn(c, q, R, true);
        // quiebres horizontales del frente, de borde a borde
        c.save(); PathOf(c, q.Out); c.clip();
        foreach (double k in new[] { .34, .66 })
        {
            double y = q.B0 - q.H * k, m = Lerp(q.X0, q.X1, k > .5 ? .62 : .35);
            Point[] edge = [P(q.X0 - 12 * S, y + 5 * S), P(Lerp(q.X0, m, .6), y - 2 * S), P(m, y + 6 * S), P(Lerp(m, q.X1, .45), y + S), P(q.X1 + 14 * S, y - 7 * S)];
            var band = edge.Concat(edge.Reverse().Select((e, i) => P(e.X, e.Y + (i % 2 == 1 ? 15 : 9) * S))).ToArray();
            Poly(c, band, "rgba(18,100,166,.3)");
            Line(c, edge, "rgba(250,254,255,.9)", 2.5 * S);
        }
        c.restore();
    }

    /// <summary>Hueco que deja el bloque.</summary>
    private void PaintHole(Lienzo c)
    {
        var k = _block;
        Poly(c, k.Hole, Vertical(k.B - k.H * .66, k.B - k.H * .27, "#0a4c88", "#1a74b5", "#3d9ed4"));
        foreach (var p in k.Cracks) Line(c, p.AsSpan(2), "#063a6b", 3 * S);
        Line(c, k.Hole.AsSpan(0, 10), "#8fd2f2", 2 * S);
        foreach (var (f, a, b) in new[] { (.18, .64, .34), (.45, .5, .32), (.7, .5, .4), (.88, .55, .36) })
        {
            double x = Lerp(k.X0, k.X1, f), y = k.B - k.H * a;
            Poly(c, [P(x, y), P(x + 11 * S, y + 5 * S), P(x + 4 * S, k.B - k.H * b)], "rgba(120,200,240,.55)");
        }
    }
}
