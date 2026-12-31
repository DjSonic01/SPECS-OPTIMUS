using Specs.Core;
namespace Specs.Controls;

internal sealed partial class MansionScene
{
    private struct Dweller { public int Kind, Room, V, Start; public bool Up; public double Phase; }

    private double _w, _h, _dpi;
    private int _scale, W, H, X0, X1, Rooms, RoomW, Gf, Uf, Top;
    private PixelLienzo _bg = null!, _frame = null!;
    private PixelLuces _light = null!;
    private PixelColor[] _pal = null!;
    private readonly PixelLienzo[][] _kinds = new PixelLienzo[6][];
    private readonly PixelLienzo[] _ghost = new PixelLienzo[4];
    private readonly Dweller[] _people = new Dweller[12];
    private readonly Fader _awake = new(12);
    private readonly (int X, int Y, int V)[] _rain = new (int, int, int)[90];
    private readonly (int X, int Y, int V, int I)[] _bats = new (int, int, int, int)[6];
    private SceneLoad _load = SceneLoad.Empty;

    public void SetLoad(in SceneLoad load) => _load = load;

    public void Resize(double w, double h) { _w = w; _h = h; _dpi = 0; }

    public void Still(Lienzo c, double w, double h) { c.fillStyle = "#0b1020"; c.fillRect(0, 0, w, h); }

    private static void Tree(PixelLienzo q, double x, double y, double h, ref PixelRng r, byte c)
        => Branch(q, x, y, -Math.PI / 2 + r.Next(-2, 3) / 10.0, h * .42, 3, ref r, c);

    private static void Branch(PixelLienzo q, double x, double y, double a, double l, int z, ref PixelRng r, byte c)
    {
        double nx = x + Math.Cos(a) * l, ny = y + Math.Sin(a) * l;
        for (int k = 0; k <= z; k++) q.Line(Floor(x) + k, Floor(y), Floor(nx) + Floor(k * .6), Floor(ny), c);
        if (z > -1 && l > 4)
        {
            int m = r.Next(2, 4);
            for (int i = 0; i < m; i++)
            {
                double angle = a + r.Next(-9, 10) / 10.0, len = l * r.Next(55, 80) / 100;
                Branch(q, nx, ny, angle, len, z - 1, ref r, c);
            }
        }
    }

    private void Build(double dpi)
    {
        _dpi = dpi;
        _scale = Math.Max(2, (int)Math.Floor(_h * dpi / 256 + .5));
        W = (int)Math.Ceiling(_w * dpi / _scale);
        H = (int)Math.Ceiling(_h * dpi / _scale);
        var q = _bg = new PixelLienzo(W, H);
        _frame = new PixelLienzo(W, H);
        _light = new PixelLuces(W, H);
        _pal = (PixelColor[])Base.Clone();
        _candles.Clear(); _fires.Clear(); _chandeliers.Clear(); _eyes.Clear(); _clock = null;
        var r = new PixelRng(66);
        X0 = Math.Min(86, Floor(W * .3));
        X1 = W - Math.Min(58, Floor(W * .1));
        int tot = X1 - X0;
        Rooms = Math.Clamp((int)Math.Floor(tot / 80.0 + .5), 1, 5);
        RoomW = tot / Rooms;
        X1 = X0 + RoomW * Rooms;
        Gf = H - 22; Uf = Gf - 76; Top = Uf - 56;
        int x0 = X0, x1 = X1, n = Rooms, rw = RoomW, gf = Gf, uf = Uf, top = Top;
        const int roomH = 70, upperH = 50;

        // cielo, luna y lomas
        q.VRamp(0, 0, W, H, Sky[0], Sky[0], Sky[1], Sky[2], Sky[3], Sky[4], Sky[5], Sky[5]);
        int mx = x1 - Floor(rw * .55), my = 26;
        q.Ellipse(mx, my, 17, 17, Moon[0]);
        q.Ellipse(mx - 6, my - 4, 4, 3, Moon[1]);
        q.Ellipse(mx + 5, my + 6, 5, 3, Moon[1]);
        q.Ellipse(mx + 7, my - 6, 2, 2, Moon[2]);
        for (int y = -30; y <= 30; y++)
            for (int x = -30; x <= 30; x++)
            {
                double d = Math.Sqrt(x * x + y * y);
                if (d > 17 && d < 30 && PixelLienzo.Dither(mx + x, my + y, (30 - d) / 26)) q.Px(mx + x, my + y, Sky[4]);
            }
        for (int i = 0; i < 5; i++)
        {
            int y = r.Next(6, 66), x = r.Next(0, W), l = r.Next(40, 110);
            for (int a = 0; a < l; a++)
            {
                int z = Floor(Math.Sin(a / (double)l * Math.PI) * 6 + Math.Sin(a * .3 + i) * 2);
                for (int j = -z; j <= Floor(z / 2.0); j++) q.Px(x + a - 30, y + j, j < -z + 2 ? Sky[3] : Sky[2]);
            }
        }
        for (int x = 0; x < W; x++)
        {
            int y = Floor(H * .56 + Math.Sin(x * .02 + 1) * 9 + Math.Sin(x * .07) * 3);
            q.Rect(x, y, 1, H - y, Trees[2]);
        }
        for (int i = 0; i < 12; i++)
        {
            int x = r.Next(0, W), high = r.Next(24, 40);
            Tree(q, x, Floor(H * .62), high, ref r, Trees[2]);
        }
        for (int x = 0; x < W; x++)
        {
            int y = Floor(gf - 12 + Math.Sin(x * .05) * 3);
            q.Rect(x, y, 1, H - y, Trees[1]);
        }

        // tejado de pizarra con buhardillas y chimeneas
        int rt = top - 40;
        const int ro = 10;
        for (int k = 0; k < 2; k++)
        {
            int cx = k == 0 ? x0 + 26 : x1 - Floor(rw * 1.3);
            q.Rect(cx, rt - 20, 15, 36, Woo[2]);
            for (int j = 0; j < 36; j += 4)
            {
                q.Rect(cx, rt - 20 + j, 15, 1, Woo[1]);
                for (int i = j % 8 != 0 ? 0 : 4; i < 15; i += 8) q.Rect(cx + i, rt - 20 + j, 1, 4, Woo[1]);
            }
            q.Rect(cx - 2, rt - 23, 19, 4, Stn[3]);
            q.Rect(cx - 2, rt - 23, 19, 1, Stn[5]);
            q.Rect(cx + 2, rt - 27, 4, 4, Red[2]);
            q.Rect(cx + 9, rt - 27, 4, 4, Red[2]);
        }
        for (int y = rt; y < top; y++)
        {
            double k = (y - rt) / (double)(top - rt);
            int a = Floor(x0 - ro + (1 - k) * 34), b = Floor(x1 + ro - (1 - k) * 34), j = y - rt;
            for (int x = a; x < b; x++)
            {
                int o = (x + j / 5 % 2 * 4) % 8;
                q.Px(x, y, j % 5 == 4 || o == 7 ? Sla[0] : (Floor(x / 8.0) * 7 + j / 5 * 13) % 5 == 0 ? Sla[2] : Sla[1]);
            }
            q.Px(a, y, Sla[3]);
        }
        q.Rect(x0 + 24, rt - 2, x1 - x0 - 48, 3, Sla[3]);
        for (int x = x0 + 26; x < x1 - 26; x += 7) { q.Rect(x, rt - 6, 1, 4, Sla[2]); q.Px(x, rt - 7, Sla[3]); }
        q.Rect(x0 - ro, top - 1, x1 - x0 + ro * 2, 3, Woo[3]);
        q.Rect(x0 - ro, top - 1, x1 - x0 + ro * 2, 1, Woo[5]);
        for (int i = 0; i < n; i++)
        {
            int x = x0 + i * rw + rw / 2 - 9, y = top - 6;
            q.Rect(x, y - 21, 19, 21, Woo[2]);
            q.Poly(Sla[2], x - 4, y - 20, x + 23, y - 20, x + 9, y - 34);
            q.Line(x - 4, y - 20, x + 9, y - 34, Sla[4]);
            q.Line(x + 9, y - 34, x + 23, y - 20, Sla[3]);
            q.Rect(x + 4, y - 17, 11, 15, Can[i % 2 != 0 ? 4 : 5]);
            q.Rect(x + 9, y - 17, 1, 15, Woo[1]);
            q.Rect(x + 4, y - 10, 11, 1, Woo[1]);
            q.Rect(x + 2, y - 2, 15, 2, Woo[4]);
        }

        // habitaciones
        void Slab(int y, int hh)
        {
            q.Rect(x0 - 5, y, x1 - x0 + 10, hh, Woo[1]);
            q.Rect(x0 - 5, y, x1 - x0 + 10, 1, Woo[4]);
            q.Rect(x0 - 5, y + 1, x1 - x0 + 10, 1, Woo[3]);
            for (int x = x0; x < x1; x += 9) q.Rect(x, y + 2, 5, hh - 3, Woo[2]);
        }
        for (int i = 0; i < n; i++)
        {
            int x = x0 + i * rw;
            Upper(i, q, x, uf, rw, upperH, 4, ref r);
            Ground(i, q, x, gf, rw, roomH, i % 4, ref r);
        }
        Slab(top + 1, 5);
        Slab(uf, 6);
        Slab(gf, 5);
        for (int i = 0; i <= n; i++)
        {
            int x = x0 + i * rw;
            bool outer = i == 0 || i == n;
            for (int floor = 0; floor < 2; floor++)
            {
                int y = floor == 0 ? top + 6 : uf + 6, hh = floor == 0 ? upperH : roomH;
                q.Rect(x - (outer ? 5 : 2), y, outer ? 10 : 4, hh, outer ? Stn[2] : Woo[1]);
                if (outer)
                    for (int j = 0; j < hh; j += 5)
                    {
                        q.Rect(x - 5, y + j, 10, 1, Stn[1]);
                        q.Rect(x - 5 + (j % 10 != 0 ? 3 : 7), y + j, 1, 5, Stn[1]);
                    }
                q.Rect(x - (outer ? 5 : 2), y, 1, hh, outer ? Stn[4] : Woo[3]);
                if (!outer)
                {
                    q.Rect(x - 2, y + hh - 30, 4, 30, Blk[0]);
                    q.Rect(x - 4, y + hh - 32, 8, 2, Woo[4]);
                    q.Rect(x - 4, y + hh - 32, 1, 32, Woo[4]);
                    q.Rect(x + 3, y + hh - 32, 1, 32, Woo[2]);
                }
            }
        }

        // sótano, tierra y raíces
        q.Rect(0, gf + 5, W, H - gf - 5, Earth[2]);
        for (int i = 0; i < 260; i++)
        {
            int x = r.Next(0, W), y = r.Next(gf + 6, H), l = r.Next(1, 5);
            q.Rect(x, y, l, 1, Earth[r.Next(1, 4)]);
        }
        q.Rect(x0 - 7, gf + 5, x1 - x0 + 14, 5, Stn[1]);
        for (int x = x0 - 7; x < x1 + 7; x += 11) { q.Rect(x, gf + 5, 10, 4, Stn[2]); q.Rect(x, gf + 5, 10, 1, Stn[3]); }
        for (int i = 0; i < 9; i++)
        {
            int x = r.Next(0, W), y = r.Next(gf + 14, H);
            q.Ball(x, y, r.Next(2, 5), 2, Stn.AsSpan(0, 4));
        }

        // jardín: árbol seco, reja, lápidas y farol
        int gx = x1 + 6;
        q.Rect(0, gf + 1, x0 - 5, 4, Grn[1]);
        q.Rect(gx - 1, gf + 1, W - gx + 1, 4, Grn[1]);
        for (int x = 0; x < W; x += 2)
            if (x < x0 - 6 || x > gx)
            {
                int y = gf - r.Next(0, 3);
                q.Rect(x, y, 1, 3, Grn[r.Next(1, 3)]);
            }
        Tree(q, x1 + 30, gf, 96, ref r, Trees[0]);
        Tree(q, 34, gf, 90, ref r, Trees[0]);
        for (int x = gx + 2; x < W; x += 6) { q.Rect(x, gf - 26, 1, 26, Ink); q.Poly(Ink, x - 1, gf - 26, x + 2, gf - 26, x, gf - 30); }
        q.Rect(gx, gf - 21, W - gx, 1, Ink);
        q.Rect(gx, gf - 6, W - gx, 1, Ink);
        ReadOnlySpan<int> tombs = stackalloc int[] { x1 + 18, 13, x1 + 40, 10, 16, 12, 58, 14 };
        for (int i = 0; i < tombs.Length; i += 2)
        {
            int x = tombs[i], hh = tombs[i + 1];
            q.Ball(x, gf - hh, 5, 5, Stn);
            q.Rect(x - 5, gf - hh, 11, hh, Stn[3]);
            q.Rect(x - 5, gf - hh, 1, hh, Stn[4]);
            q.Rect(x + 4, gf - hh, 2, hh, Stn[1]);
            q.Rect(x - 2, gf - hh + 1, 5, 1, Stn[1]);
            q.Rect(x, gf - hh - 1, 1, 6, Stn[1]);
        }

        // luces por habitación
        var light = _light;
        int RoomAt(int x) => Math.Clamp(Floor((x - x0) / (double)rw), 0, n - 1);
        foreach (var (x, y, g, big) in _candles)
        {
            bool high = y < uf;
            int i = RoomAt(x);
            light.Spot(x, y, big ? 46 : 38, big ? 40 : 34, g, .9, x0 + i * rw - 2, high ? top + 5 : uf + 5, x0 + (i + 1) * rw + 2, high ? uf + 3 : gf + 3);
        }
        foreach (var (x, y, g, small) in _fires)
        {
            int i = RoomAt(x);
            light.Spot(x, y - 6, small ? 36 : 56, small ? 28 : 46, g, 1.1, x0 + i * rw - 2, uf + 5, x0 + (i + 1) * rw + 2, gf + 3);
        }
        foreach (var (x, y, g) in _chandeliers) light.Spot(x, y + 22, 58, 58, g, 1, x - rw / 2 - 2, uf + 5, x + rw / 2 + 2, gf + 3);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                if (light.M[y * W + x] != 0) continue;
                bool inside = x > x0 && x < x1 && y > top + 5 && y < gf;
                double f = inside ? 0 : .75;
                if (inside)
                {
                    int lx = (x - x0) % rw, fl = y > uf ? gf : uf;
                    f = Boceto.Clamp(1 - Math.Abs(lx - rw * .62 - (fl - y) * .35) / (rw * .22), 0, .6) * Boceto.Clamp(1.2 - (fl - y) / 60.0, 0, 1);
                }
                if (f > .05) light.Put(x, y, 5, f);
            }

        BuildDwellers(ref r);
    }

    private void BuildDwellers(ref PixelRng r)
    {
        // (brazos, camisa, pantalón, frac, vestido, sombrero, color del sombrero, altura)
        (int Arm, byte[] Sh, byte[] Pa, bool Tail, bool Dress, int Hat, byte[] Hc, int Hh)[] looks =
        {
            (0, Blk, Blk, true, false, 1, Blk, 34), (1, Skin, Cre, false, true, 8, Cre, 32), (2, Red, Blk, false, true, 5, Woo, 31),
            (0, Cre, Blu, false, false, 7, Cre, 32), (1, Blu, Blk, true, false, 1, Stn, 33), (2, Grn, Woo, false, false, 2, Blk, 31),
        };
        for (int k = 0; k < looks.Length; k++)
        {
            var l = looks[k];
            var o = new PersonaRasgos
            {
                Ink = Ink, Eye = Eye, Sk = Skin, Sh = l.Sh, Pa = l.Pa, Hh = l.Hh, Lean = 1 + k % 3, Arm = l.Arm, Tail = l.Tail,
                Dress = l.Dress ? 16 : 0, Hat = l.Hat, Hc = l.Hc, White = Cre[4], Apron = k == 3, Seed = k * 11 + 2,
            };
            _kinds[k] = new PixelLienzo[4];
            for (int f = 0; f < 4; f++) _kinds[k][f] = Persona.Dibujar(o, f);
        }
        var ghost = new PersonaRasgos
        {
            Ink = Ink, Eye = Gey[0], Sk = Blk, Sh = Blk, Pa = Blk, Hh = 41, Lean = 1, Arm = 1, Tail = true, White = Blk[1],
            Hat = 6, Hc = Blk, Seed = 4,
        };
        for (int f = 0; f < 4; f++) _ghost[f] = Persona.Dibujar(ghost, f);
        for (int i = 0; i < _people.Length; i++)
        {
            double phase = r.Next(0, 60) / 10.0;
            int v = r.Next(5, 11);
            _people[i] = new Dweller { Kind = i % 6, Up = i % 3 == 1, Room = (i * 2 + i / 3) % Rooms, Phase = phase, V = v, Start = r.Next(0, 40) };
        }
        for (int i = 0; i < _rain.Length; i++) { int x = r.Next(0, W + 60), y = r.Next(0, H); _rain[i] = (x, y, r.Next(150, 230)); }
        for (int i = 0; i < _bats.Length; i++) { int x = r.Next(0, 60), y = r.Next(18, 70), v = r.Next(18, 34); _bats[i] = (x, y, v, r.Next(0, 9)); }
    }
}
