namespace Specs.Controls;

internal sealed partial class ZombisScene
{
    private readonly uint[] _lut = new uint[256 * 25];

    public void Draw(Lienzo c, double w, double h, double t)
    {
        if (_dpi != c.Dpi) Build(c.Dpi);
        var q = _frame;
        double e = t % 46 - 30;
        Array.Copy(_bg.P, q.P, q.P.Length);
        double fl = e > 1 && e < 12 ? (e < 1.3 ? (e - 1) / .3 : e > 9 ? 1 - (e - 9) / 3 : 1) * (.88 + .12 * Math.Sin(t * 31)) : 0;
        int gy = Gy, vx = Vx;

        // avenida al fondo: siluetas lejanas
        byte far = Fog[1];
        _horde.Step(t, 9 + _load.Cpu * 14, 3);   // asoman y se hunden en la niebla
        for (int i = 0; i < _horde.Length; i++)
        {
            if (_horde[i] <= 0) continue;
            int x = vx + Floor(Math.Sin(i * 7.3) * 34 + Math.Sin(t * .22 + i) * 4), y = gy - 12 + i * 5 % 9;
            int a = Floor(t * 2 + i) % 2, hh = Floor((7 + i * 3 % 4 + Floor((y - gy + 14) * .5)) * _horde[i]);
            if (hh < 2) continue;
            q.Rect(x, y - hh, 2, 2, far);
            q.Rect(x - 1, y - hh + 2, 4, Floor(hh * .5), far);
            q.Rect(x - 1 + a, y - Floor(hh * .4), 1, Floor(hh * .4), far);
            q.Rect(x + 2 - a, y - Floor(hh * .4), 1, Floor(hh * .4), far);
            q.Rect(x - 3, y - hh + 3, 2, 1, far);
        }
        foreach (var (x, y, v, i) in _birds)
        {
            int bx = Floor((x + t * v) % (W + 30)) - 15, a = Floor(t * 6 + i) % 3;
            q.Px(bx, y, Ink);
            q.Px(bx - 1, y - (a == 0 ? 1 : 0), Ink);
            q.Px(bx + 1, y - (a == 0 ? 1 : 0), Ink);
            q.Px(bx - 2, y + (a == 1 ? 1 : a == 0 ? -1 : 0), Ink);
            q.Px(bx + 2, y + (a == 1 ? 1 : a == 0 ? -1 : 0), Ink);
        }

        // tacho con fuego
        var (tx, ty) = _barrel;
        q.Rect(tx - 6, ty - 14, 12, 14, Con[1]);
        q.Rect(tx - 6, ty - 14, 12, 1, Con[3]);
        q.Rect(tx - 6, ty - 9, 12, 1, Con[0]);
        q.Rect(tx - 6, ty - 4, 12, 1, Con[0]);
        q.Rect(tx - 4, ty - 7, 2, 2, Fir[1]);
        q.Rect(tx + 1, ty - 7, 2, 2, Fir[1]);
        for (int j = 0; j < 13; j++)
        {
            double k = j / 13.0;
            int ww = Floor((1 - k) * 5 * (.75 + .25 * Math.Sin(j * 1.3 - t * 14)) + .5);
            int o = Floor(Math.Sin(j * .5 - t * 10) * k * 2.4 + .5);
            for (int a = -ww; a <= ww; a++)
            {
                double z = Math.Abs(a) / (ww + .6) + k * .75;
                q.Px(tx + a + o, ty - 15 - j, Fir[z < .4 ? 3 : z < .75 ? 2 : z < 1.12 ? 1 : 0]);
            }
        }

        // multitud: cuanto más trabaja la PC, más son
        double wanted = 13 + _load.Cpu * 27;
        _inside.Start(wanted);
        bool freeze = e > 1.4 && e < 9;
        double tt = e > 1.4 ? t - Math.Min(7.6, e - 1.4) : t;
        int tc = Floor(t / 46), span = W + 60;
        if (t < _nextEntry - 2) _nextEntry = 0;   // el tiempo volvió atrás
        foreach (ref var z in _crowd.AsSpan())
        {
            double x = Cross(z.X, z.V);
            // Se suman de a uno, caminando desde el borde, y se van solo cuando ya salieron de la vista.
            if (_inside.Wants(z.Order, wanted) && !freeze && t >= _nextEntry)
            {
                z.X += (z.V < 0 ? -39.9 : W + 1) - x;
                x = Cross(z.X, z.V);
                _inside.Enter(z.Order);
                _nextEntry = t + .9;
            }
            else if (x >= W && _inside.ShouldLeave(z.Order, wanted)) _inside.Leave(z.Order);
            if (!_inside[z.Order]) continue;
            var im = _kinds[z.Kind][freeze ? 4 : Floor(tt * 2.4 + z.Phase) % 4];
            q.Shade(Floor(x) + 10, z.Y - 1, 22, 3, Ink, .7);
            q.Draw(im, Floor(x), z.Y - 47 + (freeze ? Floor(Math.Sin(t * 5 + z.Phase) * 1.2) : 0), z.V < 0);
        }
        double Cross(double x0, double v) => ((x0 - (tt - tc * 7.6) * v) % span + span) % span - 40;
        foreach (var (x, y, v, i) in _papers)
        {
            int px = Floor((x + t * v) % (W + 20)) - 10, py = gy + 6 + Floor(Math.Abs(Math.Sin(t * 1.4 + i)) * -16) + Floor(y * .5);
            bool flat = Floor(t * 5 + i) % 2 != 0;
            q.Rect(px, py, flat ? 3 : 2, flat ? 1 : 2, Cre[3]);
        }
        foreach (var (x, k0, size) in _smoke)
        {
            double k = (t * .16 + k0) % 1;
            int sx = Floor(W * .52 + x * .25 + k * 22 + Math.Sin(t + x) * 3), sy = Floor(H - 8 - k * 58), rr = Floor(2 + k * size);
            for (int j = -rr; j <= rr; j++)
                for (int i = -rr; i <= rr; i++)
                    if (i * i + j * j <= rr * rr && PixelLienzo.Dither(sx + i, sy + j, .34 * (1 - k))) q.Px(sx + i, sy + j, Fog[5]);
        }
        q.Draw(_front, 0, 0);

        // la bengala
        if (e > 0 && e < 12)
        {
            int x0 = vx - 60;
            double k = Boceto.Clamp(e, 0, 1);
            int fx = Floor(e < 1 ? Boceto.Lerp(x0, vx + 6, Boceto.Sm(k)) : vx + 6 + (e - 1) * 4 + Math.Sin(e * 2) * 3);
            int fy = Floor(e < 1 ? Boceto.Lerp(gy - 20, 26, Boceto.Sm(k)) : 26 + (e - 1) * 7);
            if (e < 1.6)
                for (int i = 0; i < 40 * k; i++)
                {
                    double m = i / 40.0 * k;
                    q.Px(Floor(Boceto.Lerp(x0, fx, m)) + i % 2, Floor(Boceto.Lerp(gy - 20, fy, Boceto.Sm(m))), i % 3 != 0 ? Cre[3] : Flr[1]);
                }
            if (e > .9)
            {
                int g = 3 + Floor(t * 18) % 2;
                q.Ellipse(fx, fy, g, g, Flr[0]);
                q.Ellipse(fx, fy, 2, 2, Flr[1]);
                q.Px(fx, fy, Flr[2]);
                for (int i = 0; i < 14; i++)
                {
                    double a = i * 2.4 + t * 7;
                    int m = 4 + (i * 5 + Floor(t * 22)) % 9;
                    q.Px(Floor(fx + Math.Cos(a) * m), Floor(fy + Math.Sin(a) * m), Flr[i % 2]);
                }
                for (int i = 0; i < 16; i++) q.Px(fx + Floor(Math.Sin(i + t * 3) * 2) - Floor(i * .6), fy - 5 - i * 2, Fog[5]);
            }
        }

        // luces
        double Flicker(int i, bool dips)
        {
            double v = Math.Sin(t * 17 + i * 3) * Math.Sin(t * 5.3 + i) + Math.Sin(t * 41);
            return dips && v > 1.25 ? .25 : 1;
        }
        double neo = Floor(t * 1.6) % 7 == 3 && Floor(t * 16) % 2 != 0 ? .25 : 1;
        double nb = Floor(t * .9 + 2) % 5 == 1 && Floor(t * 13) % 2 != 0 ? .2 : 1;
        var pal = _pal;
        pal[Neon[0]] = new PixelColor(255, 74, 92) * neo;
        pal[Neon[1]] = new PixelColor(255, 170, 90) * (Floor(t * 3) % 2 != 0 ? neo : .5);
        pal[Neon[2]] = new PixelColor(84, 240, 214) * nb;
        pal[Neon[3]] = new PixelColor(40, 150, 150) * nb;
        for (int i = 0; i < 3; i++)
        {
            double v = i == 0 ? 1 : i == 1 ? .92 + .08 * Math.Sin(t * 9) : Floor(t * 11) % 9 < 7 ? 1 : .45;
            pal[Lit[i]] = new PixelColor(255, 172, 74) * v;
        }
        var amb = PixelColor.Mix(new(.8, .92, .95), new(1.12, .44, .4), fl);
        double hot = Boceto.Lerp(0, .3, _load.Temp);
        Span<Foco> groups = stackalloc Foco[]
        {
            new(new(1.5, .92, .42), .72 * Flicker(0, false) * (1 - fl * .55)),
            new(new(1.5, .92, .42), .72 * Flicker(1, true) * (1 - fl * .55)),
            new(new(1.3, .5, .55), .4 * neo),
            new(new(1.7, .3, .2), fl * .85 + hot * .4),
            new(new(1.6, .85, .35), .6 + .14 * Math.Sin(t * 13)),
            new(new(1.4, .95, .5), .5),
        };
        PixelLuces.Tabla(_lut, pal, amb, groups, Glow);
        q.Present(c, _lut, _light.M, _scale);
    }
}
