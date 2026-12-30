using System.Windows.Media;

namespace Specs.Controls;

internal sealed partial class RpgScene
{
    private PixelColor[] _pal = null!;
    private readonly uint[] _lut = new uint[256 * 21];

    private static readonly PixelColor[] DaySky = { new(70, 150, 226), new(178, 226, 244) };
    private static readonly PixelColor[] SetSky = { new(88, 54, 138), new(250, 152, 92) };
    private static readonly PixelColor[] NightSky = { new(10, 14, 48), new(46, 60, 128) };
    private static readonly int[] PartyX = { 0, 14, 5, 22 };
    private static readonly string[] Hits = { "128", "204", "176", "99" };
    private static readonly string[] Damage = { "31", "18", "44", "27" };

    private static readonly Color Shadow = Lienzo.Rgba(6, 8, 36, .9), Plain = Lienzo.Rgba(255, 255, 255), Chosen = Lienzo.Rgba(255, 227, 110),
        Faded = Lienzo.Rgba(159, 176, 240), Hot = Lienzo.Rgba(255, 156, 138), Edge = Lienzo.Rgba(10, 12, 36), Frame = Lienzo.Rgba(242, 244, 255),
        FrameShade = Lienzo.Rgba(143, 155, 208), Trough = Lienzo.Rgba(16, 20, 63), High = Lienzo.Rgba(255, 107, 74), HighShine = Lienzo.Rgba(255, 194, 168),
        Bar = Lienzo.Rgba(255, 194, 62), BarShine = Lienzo.Rgba(255, 240, 176);
    private static readonly Color[] Stripes =
    {
        Lienzo.Rgba(61, 70, 180), Lienzo.Rgba(54, 63, 169), Lienzo.Rgba(48, 56, 157), Lienzo.Rgba(42, 49, 145),
        Lienzo.Rgba(36, 42, 132), Lienzo.Rgba(30, 36, 119), Lienzo.Rgba(25, 30, 106), Lienzo.Rgba(20, 25, 94),
    };

    /// <summary>0 = día, 1 = atardecer, 2 = noche.</summary>
    private static double Phase(double t)
    {
        double k = t % 72 / 72;
        return k < .28 ? 0 : k < .4 ? (k - .28) / .12 : k < .52 ? 1 + (k - .4) / .12 : k < .84 ? 2 : k < .92 ? 2 - (k - .84) / .08 : 1 - (k - .92) / .08;
    }

    private static PixelColor SkyColor(double p, int i)
        => p < 1 ? PixelColor.Mix(DaySky[i], SetSky[i], p) : PixelColor.Mix(SetSky[i], NightSky[i], p - 1);

    private static int Floor(double v) => (int)Math.Floor(v);

    private (int X, int Y) HeroPos(int i) => (_partyX + PartyX[i], _partyY + i * 14 - 2);

    private static void DrawHero(PixelLienzo q, int i, int x, int y, double t, int pose)
    {
        q.Ellipse(x + 8, y + 23, 7, 1, Sh);
        int up = pose == 0 && Math.Sin(t * 3 + i) > .3 ? 1 : 0;
        int yy = y + up - (pose == 2 && Floor(t * 4 + i * .5) % 2 != 0 ? 4 : 0);
        if (i == 0)
        {
            byte c = KeyColors[Keys.IndexOf('m')], g = KeyColors[Keys.IndexOf('g')];
            if (pose == 1)
            {
                q.Line(x - 1, yy + 14, x - 14, yy + 8, Ink);
                q.Line(x - 1, yy + 15, x - 14, yy + 9, c);
                q.Line(x - 1, yy + 16, x - 13, yy + 10, c);
                q.Line(x - 1, yy + 17, x - 12, yy + 11, Ink);
            }
            else if (pose == 2)
            {
                q.Rect(x + 1, yy - 7, 1, 16, c);
                q.Rect(x + 2, yy - 7, 1, 16, KeyColors[Keys.IndexOf('M')]);
                q.Rect(x - 1, yy + 8, 6, 1, g);
            }
            else
            {
                q.Line(x, yy + 16, x - 5, yy + 23, c);
                q.Line(x + 1, yy + 16, x - 4, yy + 23, Ink);
                q.Px(x, yy + 15, g);
            }
        }
        q.Sprite(x, yy, Hero[i], Keys, KeyColors);
        if (i == 1)
        {
            int o = pose != 0 ? -6 : 0;
            q.Rect(x - 1, yy + 4 + o, 1, 19 - (pose != 0 ? 4 : 0), KeyColors[Keys.IndexOf('b')]);
            q.Ball(x - 1, yy + 2 + o, 3, 3, Fx.AsSpan(0, 2));
            q.Px(x - 2, yy + 1 + o, White);
        }
    }

    private static void Flame(PixelLienzo q, int x, int y, double t, int i)
    {
        int f = Floor(t * 9 + i * 3), h = 11 + f * 7 % 5;
        for (int j = 0; j < h; j++)
        {
            double k = j / (double)h;
            int w = Floor((1 - k) * 5 * (.75 + .25 * Math.Sin(j * 1.3 - t * 14 + i)) + .5);
            int o = Floor(Math.Sin(j * .5 - t * 10 + i * 2) * k * 2.4 + .5);
            for (int a = -w; a <= w; a++)
            {
                double e = Math.Abs(a) / (w + .6) + k * .75;
                q.Px(x + a + o, y - j, Fla[e < .4 ? 3 : e < .75 ? 2 : e < 1.12 ? 1 : 0]);
            }
        }
        int z = Floor(t * 13 + i * 5) % 17;
        q.Px(x + Floor(Math.Sin(z + i) * 3), y - 13 - z, Fla[1]);
    }

    public void Draw(Lienzo c, double w, double h, double t)
    {
        if (_dpi != c.Dpi) Build(c.Dpi);
        var q = _frame;
        double p = Phase(t), nt = Boceto.Clamp(p - 1, 0, 1), u = t % 40;
        PixelColor a = SkyColor(p, 0), b = SkyColor(p, 1);
        int turn = Floor(t / 40) % 3;
        Array.Copy(_bg.P, q.P, q.P.Length);
        foreach (var (fx, fy, i) in _flames) Flame(q, fx, fy, t, i);

        // coloso: entra, pelea, cae y vuelve con otro color
        int act = u < 20 ? Floor(u / 5) : -1;
        double e = u - act * 5, smash = u > 20 && u < 24 ? u - 20 : -1, all = u > 24 && u < 28 ? u - 24 : -1,
            dead = u >= 28 && u < 37 ? Boceto.Clamp((u - 28) / 1.6, 0, 1) : u >= 37 ? 1 - (u - 37) / 3 : 0;
        bool hit = act >= 0 && e > 2.1 && e < 2.9 || all > 1.6;
        int bx = _bossX + (hit ? Floor(Math.Sin(t * 60) * 2) : 0) + (smash > .8 && smash < 1.6 ? 14 : 0), by = _bossY - 92;
        var im = _boss[smash > .5 && smash < 1.5 ? 2 : Floor(t * 1.6) % 2];
        if (dead < 1)
        {
            q.Shade(bx + 14, _bossY - 6, 74, 7, Sh, .8 * (1 - dead));
            bool flash = hit && Floor(t * 16) % 2 != 0;
            for (int j = 0; j < im.H; j++)
                for (int i = 0; i < im.W; i++)
                {
                    byte v = im.P[j * im.W + i];
                    if (v == 0) continue;
                    if (dead != 0 && (PixelLienzo.Dither(i * 5 + j, j * 3, dead) || j / (double)im.H <= dead - .25)) continue;
                    q.Px(bx + i, by + j - Floor(dead * 6 * ((i * 7 + j * 3) % 5)), flash ? White : v);
                }
        }

        // el grupo
        bool won = u > 29.5 && u < 36.5;
        for (int i = 0; i < 4; i++)
        {
            var (x, y) = HeroPos(i);
            int pose = won ? 2 : 0;
            if (act == i && e > .8 && e < 4)
            {
                double g = e < 1.6 ? Boceto.Sm((e - .8) / .8) : e > 3.2 ? 1 - Boceto.Sm((e - 3.2) / .8) : 1;
                x -= Floor(g * (i % 3 == 0 ? 74 : 24));
                if (e > 1.6 && e < 3) pose = i % 3 == 0 ? 1 : 2;
            }
            if (all > .3 && all < 2.6) pose = 2;
            if (smash > 1.4 && smash < 2) x += 4;
            if (x < W - 4) DrawHero(q, i, x, y, t, pose);
            if (act == i && e < .8 && Floor(t * 5) % 2 != 0) q.Poly(Fx[2], x + 4, y - 7, x + 12, y - 7, x + 8, y - 3);
        }

        int tx = _bossX + 62, ty = _bossY - 50;
        double fl = 0;
        var flashColor = new PixelColor(255, 240, 200);
        if (act == 0 && e > 2 && e < 2.7)
        {
            double k = (e - 2) / .7;
            for (int i = 0; i < 46; i++)
            {
                double g = -2.4 + i * .06;
                if (i / 46.0 < k * 1.6 && i / 46.0 > k * 1.6 - .7)
                    for (int z = 0; z < 5; z++)
                        q.Px(Floor(tx + Math.Cos(g) * (34 - z)), Floor(ty + Math.Sin(g) * (30 - z) + 8), z < 2 ? White : Fx[2]);
            }
            fl = 1 - k;
        }
        if (act == 1 && e > 1.7 && e < 3.1)
        {
            int f = Floor(e * 14);
            var r = new PixelRng((uint)(f + 3));
            for (int n = 0; n < 3; n++)
            {
                int x = tx - 24 + n * 26 + r.Next(-6, 7), y = 0;
                while (y < _bossY - 20)
                {
                    int nx = x + r.Next(-9, 10), ny = y + r.Next(8, 18);
                    q.Line(x, y, nx, ny, White);
                    q.Line(x + 1, y, nx + 1, ny, Fx[0]);
                    q.Line(x - 1, y, nx - 1, ny, Fx[1]);
                    x = nx; y = ny;
                }
            }
            fl = f % 2 != 0 ? 1 : .4;
            flashColor = new(140, 190, 255);
        }
        if (act == 2 && e > 1.7 && e < 3)
        {
            var (x, y) = HeroPos(2);
            double k = Boceto.Clamp((e - 1.7) * 4, 0, 1);
            int x0 = x - 26;
            for (int i = 0; i < (x0 - tx) * k; i++)
            {
                double v = Math.Sin(i * .35 - t * 22), y0 = Boceto.Lerp(y + 8, ty + 6, i / (double)(x0 - tx));
                for (int z = -4; z <= 4; z++)
                    q.Px(x0 - i, Floor(y0 + z + v), Math.Abs(z) < 2 ? White : Fx[(Floor(i / 7.0 - t * 9) % 4 + 4) % 4]);
            }
            fl = .8;
            flashColor = new(170, 255, 230);
        }
        if (act == 3 && e > 2 && e < 2.9)
        {
            for (int n = 0; n < 3; n++)
            {
                double k = (e - 2 - n * .22) / .25;
                if (k > 0 && k < 1.4)
                    for (int i = 0; i < 26 * Math.Min(1, k); i++)
                    {
                        q.Px(tx - 16 + n * 12 - i + 14, ty - 8 + i, White);
                        q.Px(tx - 15 + n * 12 - i + 14, ty - 8 + i, Fx[2]);
                    }
            }
            fl = .5;
        }
        if (smash > 1 && smash < 2.4)
        {
            double k = (smash - 1) / 1.4;
            for (int i = 0; i < 60; i++)
            {
                double g = i / 60.0 * Boceto.TAU, rr = 14 + k * 150;
                q.Px(Floor(_bossX + 90 + Math.Cos(g) * rr), Floor(_bossY + Math.Sin(g) * rr * .26), k < .5 ? Fx[2] : Flo[5]);
            }
            var r = new PixelRng(9);
            for (int i = 0; i < 26; i++)
            {
                int v = r.Next(30, 130), x = _bossX + 86 + r.Next(-50, 110), y = _bossY - Floor(v * k * 1.6 - 150 * k * k);
                q.Rect(x, y, 2 + i % 3, 2, Flo[3 + i % 3]);
            }
            fl = .4 * (1 - k);
        }
        if (all > .4 && all < 2.8)
        {
            double k = (all - .4) / 2.4;
            for (int i = 0; i < 90; i++)
            {
                double g = i * 2.4 + t * 5, rr = 60 * (1 - k) + i % 9 * 3;
                q.Px(Floor(tx + Math.Cos(g) * rr * 1.2), Floor(ty + Math.Sin(g) * rr * .8 - i % 30), Fx[i % 4]);
            }
            if (k > .5)
                for (int i = 0; i < 7; i++) q.Rect(tx - 9 + i * 3 - 1, 0, 2, _bossY - 6, i % 2 != 0 ? White : Fx[2]);
            fl = k;
        }
        if (won)
        {
            var r = new PixelRng(5);
            for (int i = 0; i < 40; i++)
            {
                double y = (r.Next(0, 200) + t * 26 * (1 + i % 3 * .3)) % 170;
                q.Px(Floor(r.Next(Floor(W * .3), W) + Math.Sin(t * 2 + i) * 4), Floor(y), Fx[i % 4]);
            }
        }

        // paleta: cielo, luz del día, fuego, núcleo del coloso según la temperatura
        var pal = _pal;
        for (int i = 0; i < 8; i++) pal[Sky[i]] = PixelColor.Mix(a, b, i / 7.0);
        for (int i = 0; i < Star.Length; i++)
            pal[Star[i]] = PixelColor.Mix(PixelColor.Mix(a, b, .5), new(255, 252, 230), nt * (.5 + .5 * Math.Sin(t * 2.2 + i * 2)));
        var hue = _load.Temp < .5
            ? PixelColor.Mix(new(40, 210, 255), new(168, 110, 255), _load.Temp * 2)
            : PixelColor.Mix(new(168, 110, 255), new(255, 60, 30), _load.Temp * 2 - 1);
        double pu = .7 + .3 * Math.Sin(t * 4);   // ritmo fijo: la temperatura cambia el color, no el tiempo
        pal[Heart[0]] = hue * (.55 * pu);
        pal[Heart[1]] = hue * pu;
        pal[Heart[2]] = PixelColor.Mix(hue, new(255, 255, 255), .75);
        var tint = turn == 0 ? new PixelColor(1, 1, 1) : turn == 1 ? new PixelColor(.82, 1.02, 1.3) : new PixelColor(1.32, .82, .66);
        foreach (byte v in Sto) pal[v] = Base[v] * tint;
        var amb = PixelColor.Mix(
            p < 1 ? PixelColor.Mix(new(.95, .97, 1), new(.92, .74, .7), p) : PixelColor.Mix(new(.92, .74, .7), new(.4, .46, .74), nt),
            new(1, 1, 1), fl * .25);
        var day = p < 1 ? PixelColor.Mix(new(1, .95, .8), new(1, .6, .35), p) : PixelColor.Mix(new(1, .6, .35), new(.35, .5, .95), nt);
        double fire = Boceto.Lerp(.2, .62, Boceto.Clamp(p, 0, 1.2) / 1.2);
        double Flicker(int i) => fire * (.86 + .1 * Math.Sin(t * 11 + i * 2) + .06 * Math.Sin(t * 23 + i));
        Span<Foco> groups = stackalloc Foco[]
        {
            new(new(1.35, .82, .4), Flicker(0)),
            new(new(1.35, .78, .36), Flicker(1)),
            new(day, .42),
            new(flashColor * (1 / 200.0), fl),
            new(hue * (1 / 210.0), dead > .5 ? 0 : .32 * pu),
        };
        PixelLuces.Tabla(_lut, pal, amb, groups, Glow);
        q.Present(c, _lut, _light.M, _scale);

        // ventanas
        double unit = _scale / c.Dpi;
        int wy = H - 58, ww = Math.Min(184, W - 90), wx = W - ww - 5, nw = Math.Min(92, wx - 84);
        var bars = (_load.Cpu, _load.Ram, _load.Gpu, _load.Disk);
        if (_painted != bars) PaintHud(bars);
        _hud.Show(c, unit);
        if (nw > 50)
        {
            Write(c, unit, _bosses[turn], wx - nw + 6, wy + 10, Plain, _font8, "left", nw - 11);
            if (dead > .9) Write(c, unit, _down, wx - nw + 6, wy + 21, Faded, _font8, "left", nw - 11);
        }
        for (int i = 0; i < 4; i++)
        {
            double y = wy + 8.5 + i * 10;
            double? v = i switch { 0 => _load.Cpu, 1 => _load.Ram, 2 => _load.Gpu, _ => _load.Disk };
            Write(c, unit, _names[i], wx + 8, y, act == i ? Chosen : Plain, _font8, "left", 56);
            Write(c, unit, v is { } use ? Floor(use * 100 + .5) + " %" : _noData, wx + 88, y, Plain, _font8, "right");
            if (i is 0 or 2)
            {
                double? temp = i == 0 ? _load.CpuTempC : _load.GpuTempC;
                Write(c, unit, temp is { } g ? Floor(g + .5) + " °C" : _noData, wx + 122, y, temp > 80 ? Hot : Plain, _font8, "right");
            }
        }

        string msg = act >= 0 && e > .8 && e < 3.6 ? _moves[act] : smash >= 0 ? _slam : all >= 0 ? _allOut : won ? _victory : "";
        if (msg.Length > 0)
        {
            _banner.Show(c, unit);
            Write(c, unit, msg, W / 2, 34, Plain, _font9, "center", 192);
        }

        if (act >= 0) Number(c, unit, Hits[act], tx, ty + 6, (e - 2.3) / 1.2);
        if (all > 0) Number(c, unit, "9999", tx, ty, (all - 2) / 1.6);
        if (smash > 1.5)
            for (int i = 0; i < 4; i++)
            {
                var (x, y) = HeroPos(i);
                Number(c, unit, Damage[i], x + 8, y + 6, (smash - 1.5) / 1.2);
            }
    }

    // ---------- interfaz del juego (coordenadas en píxeles de arte; «unit» las lleva a la ventana) ----------

    /// <summary>Las dos ventanas de abajo con las barras de uso; sin dato, la barra queda vacía.</summary>
    private void PaintHud((double Cpu, double? Ram, double? Gpu, double? Disk) use)
    {
        _painted = use;
        int wy = H - 58, ww = Math.Min(184, W - 90), wx = W - ww - 5, nw = Math.Min(92, wx - 84);
        _hud.Panel(wx, wy, ww, 47);
        if (nw > 50) _hud.Panel(wx - nw - 2, wy, nw, 47);
        for (int i = 0; i < 4; i++)
        {
            double y = wy + 8.5 + i * 10;
            _hud.Box(wx + 128, y - 3, ww - 136, 6, Frame);
            _hud.Box(wx + 129, y - 2, ww - 138, 4, Trough);
            if ((i switch { 0 => use.Cpu, 1 => use.Ram, 2 => use.Gpu, _ => use.Disk }) is not { } level) continue;
            double len = (ww - 138) * Boceto.Clamp(level, .02, 1);
            _hud.Box(wx + 129, y - 2, len, 4, level > .85 ? High : Bar);
            _hud.Box(wx + 129, y - 2, len, 1.4, level > .85 ? HighShine : BarShine);
        }
        _hud.Commit();
    }

    private void Number(Lienzo c, double unit, string v, double x, double y, double k)
    {
        if (k > 0 && k < 1) Write(c, unit, v, x, y - Math.Abs(Math.Sin(Math.Min(1, k * 1.6) * Math.PI)) * 12, Plain, _font11, "center");
    }
}
