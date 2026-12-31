using Specs.Core;
namespace Specs.Controls;

internal sealed partial class MansionScene
{
    private readonly uint[] _lut = new uint[256 * 25];
    private static readonly double[] Bolt = { 1, .3, 1, .8, .4, .2 };

    /// <summary>Ida y vuelta entre 0 y <paramref name="m"/>, y si está volviendo.</summary>
    public void Draw(Lienzo c, double w, double h, double t)
    {
        if (_dpi != c.Dpi) Build(c.Dpi);
        var q = _frame;
        const double period = 44;
        double e = t % period - 26;
        Array.Copy(_bg.P, q.P, q.P.Length);
        double bolt = e > 0 && e < .9 ? Bolt[Math.Min(5, Floor(e * 7))] : 0;
        double far = Math.Max(0, Math.Sin(t * .61) * Math.Sin(t * 2.3) - .86) * 5;
        bool off = e > .2 && e < 10;
        // fuerza de la llama de cada grupo: se apagan con el rayo y se van encendiendo de a una
        double Lit(int g) => !off ? 1 : e < .6 ? 1 - (e - .2) / .4 : e > 6.4 + g * .7 ? Boceto.Clamp((e - 6.4 - g * .7) / .3, 0, 1) : 0;

        if (e > 0 && e < .5)
        {
            var r = new PixelRng((uint)(Floor(t / period) + 9));
            int x = X1 - r.Next(10, 60), y = 0;
            while (y < Top - 34)
            {
                int a = x + r.Next(-8, 9), b = y + r.Next(5, 12);
                q.Line(x, y, a, b, Cre[4]);
                q.Line(x + 1, y, a + 1, b, Sky[6]);
                if (r.Next(0, 3) == 0)
                {
                    int fx = a + r.Next(-16, 17), fy = b + r.Next(8, 18);
                    q.Line(a, b, fx, fy, Sky[6]);
                }
                x = a; y = b;
            }
        }
        foreach (var (x, y, v, i) in _bats)
        {
            int bx = Floor(W + 10 - (x * 7 + t * v) % (W + 40)), by = y + Floor(Math.Sin(t * 3 + i) * 5), a = Floor(t * 9 + i) % 2;
            q.Px(bx, by, Ink);
            q.Rect(bx - 3, by - a, 3, 1, Ink);
            q.Rect(bx + 1, by - a, 3, 1, Ink);
            q.Px(bx - 4, by + 1 - a, Ink);
            q.Px(bx + 4, by + 1 - a, Ink);
        }
        if (_clock is var (cx, cy))
        {
            double a = Math.Sin(t * 3) * .4;
            int px = Floor(cx + Math.Sin(a) * 16 + .5);
            q.Line(cx, cy + 1, px, cy + 17, Gld[2]);
            q.Ellipse(px, cy + 18, 1, 1, Gld[4]);
        }
        foreach (var (x, y, g) in _chandeliers)
        {
            double a = Math.Sin(t * 1.1) * .05;
            int lx = Floor(x + a * 20);
            q.Line(x, y, lx, y + 14, Gld[1]);
            q.Rect(lx - 14, y + 18, 29, 2, Gld[3]);
            q.Rect(lx - 14, y + 19, 29, 1, Gld[1]);
            q.Line(lx, y + 13, lx - 13, y + 18, Gld[2]);
            q.Line(lx, y + 13, lx + 13, y + 18, Gld[2]);
            q.Ball(lx, y + 21, 2, 2, Gld);
            for (int i = -2; i <= 2; i++)
            {
                q.Rect(lx + i * 6, y + 14, 1, 4, Cre[4]);
                if (Lit(g) <= .5) continue;
                q.Px(lx + i * 6, y + 13, Fla[2]);
                q.Px(lx + i * 6, y + 12, Fla[3]);
                if (Floor(t * 8 + i) % 3 != 0) q.Px(lx + i * 6, y + 11, Fla[1]);
            }
        }
        foreach (var (x, y, g, _) in _candles)
        {
            if (Lit(g) > .5)
            {
                int f = Floor(t * 8 + x) % 3;
                q.Px(x, y, Fla[2]);
                q.Px(x + 1, y, Fla[2]);
                q.Px(x + (f == 0 ? 1 : 0), y - 1, Fla[3]);
                if (f != 0) q.Px(x + (f == 1 ? 0 : 1), y - 2, Fla[1]);
            }
            else if (e < 3) q.Px(x + Floor(Math.Sin(t * 4 + x)), y - 2 - Floor(e * 4), Stn[3]);
        }
        foreach (var (x, y, g, small) in _fires)
        {
            double size = (small ? .55 : 1) * (.55 + _load.Temp * .6) * Math.Max(.25, Lit(g));
            int hh = Floor(18 * size);
            for (int j = 0; j < hh; j++)
            {
                double k = j / (double)hh;
                int ww = Floor((1 - k) * 8 * size * (.75 + .25 * Math.Sin(j * 1.3 - t * 14)) + .5);
                int o = Floor(Math.Sin(j * .5 - t * 10) * k * 2.4 + .5);
                for (int a = -ww; a <= ww; a++)
                {
                    double z = Math.Abs(a) / (ww + .6) + k * .75;
                    q.Px(x + a + o, y - j, Fla[z < .4 ? 3 : z < .75 ? 2 : z < 1.12 ? 1 : 0]);
                }
            }
        }

        // habitantes: cuanto más trabaja la PC, más salen a caminar
        int walk = Math.Max(1, RoomW - 40);
        _awake.Step(t, 3 + _load.Cpu * 9.2, 1.6);
        for (int i = 0; i < _people.Length; i++)
        {
            double here = _awake[i];
            if (here <= 0) continue;
            ref readonly var p = ref _people[i];
            var (d, back, wait) = StageRules.Room(p.Start + t * p.V + i % 4 * walk, walk);
            var im = _kinds[p.Kind][wait ? 1 : Floor(t * 2.6 + p.Phase) % 4];
            int y = p.Up ? Uf : Gf, x = X0 + p.Room * RoomW + 1 + Floor(d);
            q.Shade(x + 11, y - 1, 20, 2, Ink, .6 * here);
            if (here >= 1) { q.Draw(im, x, y - 47, !back); continue; }
            for (int j = 0; j < im.H; j++)   // se materializan y se desvanecen, como corresponde a la casa
                for (int k = 0; k < im.W; k++)
                {
                    byte v = im.P[j * im.W + (back ? k : im.W - 1 - k)];
                    if (v != 0 && PixelLienzo.Dither(k, j, here)) q.Px(x + k, y - 47 + j, v);
                }
        }
        if (off && e > 1.2 && e < 8)
        {
            double k = (e - 1.2) / 6.8;
            int x = Floor(X0 + RoomW * .4 + k * (X1 - X0 - RoomW * .5));
            var im = _ghost[Floor(t * 3) % 4];
            for (int j = 0; j < 48; j++)
                for (int i = 0; i < 40; i++)
                {
                    byte v = im.P[j * 40 + 39 - i];
                    if (v != 0 && !(k < .1 && PixelLienzo.Dither(i, j, 1 - k * 10)) && !(k > .9 && PixelLienzo.Dither(i, j, (k - .9) * 10)))
                        q.Px(x + i - 20, Gf - 47 + j, v);
                }
        }
        if (off && e > 1)
            foreach (var (x, y, x2) in _eyes)
                if (Floor(t * 1.3 + x) % 5 != 0) { q.Px(x, y, Gey[1]); q.Px(x2, y, Gey[1]); }
        foreach (var (x0, y0, v) in _rain)
        {
            int y = Floor((y0 + t * v) % (H + 20)) - 10;
            int x = Floor(((x0 - (y + 10) * .3) % (W + 60) + W + 60) % (W + 60)) - 10;
            if (x > X0 - 8 && x < X1 + 6 && y > Top - 36 && (y > Top - 4 || (x > X0 + 22 && x < X1 - 22))) continue;
            if (y >= Gf) continue;
            q.Px(x, y, Rain);
            q.Px(x, y + 1, Rain);
            q.Px(x - 1, y + 3, Rain);
        }

        // paleta y luces
        double fl = Boceto.Clamp(bolt + far * .3, 0, 1);
        var pal = _pal;
        for (int i = 0; i < Sky.Length; i++) pal[Sky[i]] = PixelColor.Mix(Base[Sky[i]], new(205, 220, 240), fl * (.3 + i * .08));
        pal[Gey[0]] = new(255, 60, 50);
        pal[Gey[1]] = new(220, 235, 160);
        double up = Lit(4);
        for (int i = 0; i < Can.Length; i++)
            pal[Can[i]] = i > 3
                ? i == 5 && up > .5 ? new(255, 176, 84) : new(44 + fl * 150, 66 + fl * 150, 84 + fl * 150)
                : default;
        var amb = new PixelColor(.7 + fl * .5, .82 + fl * .5, .84 + fl * .5);
        double Flame(int g) => Lit(g) * (.62 + .07 * Math.Sin(t * 9 + g * 2) + .05 * Math.Sin(t * 21 + g));
        var warm = new PixelColor(1.75, 1.08, .52);
        Span<Foco> groups = stackalloc Foco[]
        {
            new(warm, Flame(0)), new(warm, Flame(1)), new(warm, Flame(2)), new(warm, Flame(3)), new(warm, Flame(4)),
            new(new(.75, 1.05, 1.1), .28 + fl * 1.2),
        };
        PixelLuces.Tabla(_lut, pal, amb, groups, Glow);
        q.Present(c, _lut, _light.M, _scale);
    }
}
