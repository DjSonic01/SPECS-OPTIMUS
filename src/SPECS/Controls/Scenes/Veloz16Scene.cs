namespace Specs.Controls;

/// <summary>
/// «Velocidad 16-Bit»: cañón de basalto con pasto turquesa, cristales, cascadas y un riel de luz.
/// Las capas se arman una vez como tiras que dan la vuelta; el día pasa a atardecer, noche y amanecer
/// cambiando solo la paleta.
/// </summary>
internal sealed class Veloz16Scene : ISkinScene
{
    // ---------- paleta ----------
    private const byte Sky = 1;                                   // 1..8 del cenit al horizonte
    private const byte CloudHi = 9, CloudMid = 10, CloudLo = 11;
    private const byte FarHi = 12, FarMid = 13, FarLo = 14, FarSnow = 15, FarSnowLo = 16;
    private const byte MidHi = 17, MidMid = 18, MidLo = 19, MidGrass = 20, MidFall = 21;
    private const byte RockHi = 22, RockMid = 23, RockLo = 24, RockDark = 25, Ink = 26;
    private const byte GrassHi = 27, Grass = 28, GrassLo = 29, GrassDark = 30;
    private const byte Water = 31;                                // 31..34 rotan
    private const byte Foam = 35, Mist = 36;
    private const byte Fuchsia = 37, Violet = 40, Aqua = 43;      // tres tonos cada uno, laten
    private const byte White = 46, Yellow = 47, Orange = 48;
    private const byte Metal = 49, MetalHi = 50, RailGlow = 51, RailCore = 52;
    private const byte Wood = 53, WoodLo = 54, Rope = 55;
    private const byte SockA = 56, SockB = 57, Bird = 58;
    private const byte Star = 59, AuroraA = 60, AuroraB = 61, AuroraC = 62, Disc = 63, DiscLo = 64;
    private const byte FrontHi = 65, Front = 66, FrontLo = 67;
    private const byte Deep = 68, DeepLo = 69;
    private const int Colors = 70;

    // color base (de día) y cuánto lo lava la bruma; Lit = no lo oscurece la noche
    private static readonly (byte I, string Hex, double Haze, double Lit)[] Base =
    {
        (FarHi, "#7FA6D8", .45, 0), (FarMid, "#5D80C0", .42, 0), (FarLo, "#47609E", .40, 0), (FarSnow, "#E4FBFF", .25, 0), (FarSnowLo, "#A9D4EE", .30, 0),
        (MidHi, "#8C7CC8", .22, 0), (MidMid, "#63549E", .22, 0), (MidLo, "#443A78", .22, 0), (MidGrass, "#3FBFB4", .28, 0), (MidFall, "#CDEFFF", .25, .2),
        (RockHi, "#8A86B4", 0, 0), (RockMid, "#5A5484", 0, 0), (RockLo, "#3A3460", 0, 0), (RockDark, "#262046", 0, 0), (Ink, "#120E2C", 0, 0),
        (GrassHi, "#A8FFE0", 0, .3), (Grass, "#1FE0C8", 0, .18), (GrassLo, "#129E9C", 0, .05), (GrassDark, "#0B6170", 0, 0),
        (Foam, "#F2FFFF", 0, .35), (Mist, "#A8DCEC", .15, .2),
        (White, "#FFFFFF", 0, 1), (Yellow, "#FFD93B", 0, 1), (Orange, "#FF8A2A", 0, 1),
        (Metal, "#3B4270", 0, .1), (MetalHi, "#8D97C8", 0, .2), (RailGlow, "#1FC8E8", 0, 1), (RailCore, "#E8FFFF", 0, 1),
        (Wood, "#C98A52", 0, 0), (WoodLo, "#7E4C3A", 0, 0), (Rope, "#D8C49A", 0, .1),
        (SockA, "#FF4FA0", 0, .35), (SockB, "#FFF2F8", 0, .35), (Bird, "#1A1C50", 0, 0),
        (FrontHi, "#1C8E8A", 0, 0), (Front, "#142A52", 0, 0), (FrontLo, "#0A1236", 0, 0), (Deep, "#1B4F9E", 0, 0), (DeepLo, "#133474", 0, 0),
    };

    private sealed record Phase(string[] Sky, string[] Cloud, double R, double G, double B, string Haze, string Disc, string DiscLo);
    private static readonly Phase[] Phases =
    {
        new(new[] { "#1D3C9E", "#2450B6", "#2C6ACC", "#3886DA", "#4CA4E6", "#6CC2EE", "#96DCF4", "#C6F2F4" },
            new[] { "#FFFFFF", "#CFEAFA", "#93C2EC" }, 1, 1, 1, "#9AD8F2", "#FFFBE0", "#FFE68A"),
        new(new[] { "#1C1452", "#32206A", "#54297C", "#823282", "#B8427C", "#E4626A", "#FF925C", "#FFC870" },
            new[] { "#FFD9A0", "#F5828A", "#94458C" }, 1.02, .72, .74, "#E8707A", "#FFF0A0", "#FF9A4A"),
        new(new[] { "#05071C", "#070A28", "#0A1038", "#0A1440", "#0F1C50", "#14265E", "#1A326C", "#234078" },
            new[] { "#3C4C8C", "#283470", "#192256" }, .36, .46, .78, "#1E3470", "#EAF2FF", "#A9BCE8"),
        new(new[] { "#24286A", "#3A3A84", "#5A509C", "#846AAC", "#B284B0", "#DE9EAA", "#FFC2A4", "#FFE6B6" },
            new[] { "#FFF0DC", "#F4B6C0", "#A884BC" }, .94, .82, .9, "#E0AEC0", "#FFFDE8", "#FFC9A0"),
    };
    // hora en segundos → fase (ciclo de 90 s); entre dos marcas distintas se pasa por escalones
    private static readonly (double T, int P)[] Clock = { (0, 0), (19, 0), (25, 1), (37, 1), (45, 2), (63, 2), (70, 3), (81, 3), (90, 0) };

    private readonly uint[][] _palettes = new uint[4][];
    private readonly uint[] _pal = new uint[Colors];

    private static uint Rgb(string s) => PixelLienzo.Rgb(s);

    private static uint[] BuildPalette(Phase p)
    {
        var pal = new uint[Colors];
        for (int i = 0; i < 8; i++) pal[Sky + i] = Rgb(p.Sky[i]);
        for (int i = 0; i < 3; i++) pal[CloudHi + i] = Rgb(p.Cloud[i]);
        uint haze = Rgb(p.Haze);
        foreach (var (i, hex, hz, lit) in Base)
        {
            uint c = Rgb(hex);
            uint Ch(int s, double m) => (uint)Math.Min(255, ((c >> s) & 255) * (m + (1 - m) * lit)) << s;
            pal[i] = PixelLienzo.Mix(0xFF000000 | Ch(16, p.R) | Ch(8, p.G) | Ch(0, p.B), haze, hz);
        }
        pal[Disc] = Rgb(p.Disc); pal[DiscLo] = Rgb(p.DiscLo);
        return pal;
    }

    /// <summary>Paleta del instante y cuánto hay de noche (0..1).</summary>
    private double SetPalette(double t)
    {
        double h = t % 90;
        int k = 0;
        while (Clock[k + 1].T <= h) k++;
        var (t0, a) = Clock[k];
        var (t1, b) = Clock[k + 1];
        double f = Math.Floor((h - t0) / (t1 - t0) * 10) / 10;
        for (int i = 1; i < Colors; i++) _pal[i] = PixelLienzo.Mix(_palettes[a][i], _palettes[b][i], f);

        // agua: cuatro tonos que corren
        double night = (a == 2 ? 1 - f : 0) + (b == 2 ? f : 0);
        ReadOnlySpan<uint> water = stackalloc uint[] { 0xFF2E86D0, 0xFF4FB4E8, 0xFF9AE4F8, 0xFF4FB4E8 };
        int shift = (int)(t * 9) % 4;
        for (int i = 0; i < 4; i++) _pal[Water + i] = PixelLienzo.Mix(water[(i + 4 - shift) % 4], 0xFF0C1C5C, night * .55);
        // cristales: laten despacio, cada color a su tiempo
        Gem(Fuchsia, 0xFFFF4FA0, t * 1.7);
        Gem(Violet, 0xFF9A5CFF, t * 1.7 + 2.1);
        Gem(Aqua, 0xFF38D8FF, t * 1.7 + 4.2);
        return night;
    }

    private void Gem(int i, uint color, double phase)
    {
        double k = .5 + .5 * Math.Sin(phase);
        _pal[i] = PixelLienzo.Mix(PixelLienzo.Mix(color, 0xFFFFFFFF, .5), 0xFFFFFFFF, k * .35);
        _pal[i + 1] = PixelLienzo.Mix(color, 0xFFFFFFFF, k * .25);
        _pal[i + 2] = PixelLienzo.Mix(color, 0xFF1A0C50, .55 - k * .2);
    }

    // ---------- armado ----------
    private double _w, _h, _dpi;
    private int _scale, W, H;
    private PixelLienzo _frame = null!, _sky = null!, _clouds = null!, _far = null!, _mid = null!, _cliffs = null!, _rail = null!, _front = null!;
    private readonly List<(int X, int Y, PixelLienzo Sprite, int Seed)> _gems = new();
    private readonly List<(int X, int Y)> _socks = new(), _falls = new();
    private readonly List<(int X, int Y, int S)> _stars = new();

    public void Resize(double w, double h) { _w = w; _h = h; _dpi = 0; }

    public void Still(Lienzo c, double w, double h) { }

    private void Build(double dpi)
    {
        _dpi = dpi;
        _scale = Math.Max(1, (int)Math.Round(_h * dpi / 216));
        W = (int)Math.Ceiling(_w * dpi / _scale);
        H = (int)Math.Ceiling(_h * dpi / _scale);
        for (int i = 0; i < 4; i++) _palettes[i] = BuildPalette(Phases[i]);
        _gems.Clear(); _socks.Clear(); _falls.Clear(); _stars.Clear();
        _frame = new PixelLienzo(W, H);
        BuildSky();
        BuildClouds(new PixelRng(11));
        BuildFar(new PixelRng(5));
        BuildMid(new PixelRng(23));
        BuildCliffs(new PixelRng(41));
        BuildRail();
        BuildFront(new PixelRng(77));
    }

    private void BuildSky()
    {
        _sky = new PixelLienzo(W, H);
        double horizon = H * .74;
        for (int y = 0; y < H; y++)
        {
            double v = Math.Min(6.999, y / horizon * 7);
            int band = (int)v;
            double f = Math.Clamp((v - band - .3) / .7, 0, 1);   // franja lisa y transición tramada
            for (int x = 0; x < W; x++)
                _sky.P[y * W + x] = (byte)(Sky + band + (PixelLienzo.Dither(x, y, f) ? 1 : 0));
        }
        var r = new PixelRng(3);
        for (int i = 0; i < W * H / 260; i++) _stars.Add((r.Next(0, W), r.Next(0, (int)(H * .66)), r.Next(0, 100)));
    }

    private void BuildClouds(PixelRng r)
    {
        _clouds = new PixelLienzo(Math.Max(560, W + 80), H, true);
        for (int x = 0, n = 0; x < _clouds.W - 90; n++)
        {
            int y = (int)(H * (n % 2 == 0 ? .50 : .22)) + r.Next(-8, 9), wide = r.Next(46, 84);
            Cumulus(_clouds, x, y, wide, ref r);
            x += wide + r.Next(34, 90);
        }
    }

    /// <summary>Nube de base plana: unión de bochas; la luz sale del contorno de arriba a la izquierda.</summary>
    private static void Cumulus(PixelLienzo l, int x, int y, int wide, ref PixelRng r)
    {
        var balls = new List<(int X, int Y, int R)>();
        for (int i = 8; i < wide - 6; i += r.Next(7, 12))
        {
            double mound = Math.Sin(i * Math.PI / wide);
            int rad = (int)(3 + mound * r.Next(6, 15));
            balls.Add((x + i, y - (int)(rad * .5), rad));
        }
        bool In(int px, int py) => py <= y && balls.Exists(b => (px - b.X) * (px - b.X) + (py - b.Y) * (py - b.Y) <= b.R * b.R);
        for (int py = y - 26; py <= y; py++)
            for (int px = x - 8; px < x + wide + 10; px++)
            {
                if (!In(px, py)) continue;
                byte c = !In(px - 1, py - 3) ? CloudHi : !In(px - 3, py - 6) && PixelLienzo.Dither(px, py, .5) ? CloudHi : CloudMid;
                int depth = py - (y - 6);
                if (depth > 0 && PixelLienzo.Dither(px, py, depth / 5.0)) c = CloudLo;
                l.Px(px, py, c);
            }
        l.Rect(x + wide / 3, y + 2, wide / 2, 1, CloudLo);
        l.Rect(x - 6, y - 1, 12, 1, CloudMid);
        l.Rect(x + wide - 4, y, 16, 1, CloudLo);
    }

    private void BuildFar(PixelRng r)
    {
        _far = new PixelLienzo(Math.Max(600, W + 60), H, true);
        int baseY = (int)(H * .80);
        for (int pass = 0; pass < 2; pass++)
            for (int x = pass * 37; x < _far.W - 20; x += r.Next(52, 96))
            {
                int high = (int)(H * (pass == 0 ? .30 : .19)) + r.Next(-10, 11);
                int top = baseY - high, wl = high * r.Next(8, 12) / 10, wr = high * r.Next(8, 13) / 10;
                _far.Poly(FarMid, x - wl, baseY, x - wl / 2, top + high * 2 / 5, x - wl / 3, top + high * 2 / 7, x, top, x + wr / 4, top + high / 4, x + wr / 2, top + high / 3, x + wr, baseY);
                // ladera en sombra con arista quebrada
                _far.Poly(FarLo, x, top, x + wr / 4, top + high / 4, x + wr / 2, top + high / 3, x + wr, baseY, x + wr / 5, baseY, x + wr / 8, top + high * 3 / 5, x - 3, top + high * 2 / 5, x + 3, top + high / 5);
                // contrafuerte iluminado
                _far.Poly(FarHi, x, top, x - wl / 3, top + high * 2 / 7, x - wl / 2, top + high * 2 / 5, x - wl * 3 / 5, top + high * 3 / 5, x - wl / 4, top + high / 2, x - wl / 6, top + high / 3);
                if (pass == 0)
                {
                    int s = high / 4;
                    _far.Poly(FarSnow, x, top, x - s * 4 / 5, top + s, x - s / 2, top + s - 2, x - s / 4, top + s + 4, x, top + s - 1, x + s / 6, top + s / 2);
                    _far.Poly(FarSnowLo, x, top, x + s / 6, top + s / 2, x, top + s - 1, x + s / 3, top + s + 2, x + s / 2, top + s - 2, x + s * 3 / 4, top + s - 1);
                }
            }
        // bruma tramada al pie
        for (int y = baseY - 14; y < H; y++)
            for (int x = 0; x < _far.W; x++)
                if (y >= baseY || (_far.Get(x, y) != 0 && PixelLienzo.Dither(x, y, (y - baseY + 14) / 16.0))) _far.Px(x, y, FarHi);
    }

    private void BuildMid(PixelRng r)
    {
        _mid = new PixelLienzo(Math.Max(640, W + 60), H, true);
        int baseY = (int)(H * .86);
        int x = 0;
        for (int n = 0; x < _mid.W - 70; n++)
        {
            if (n % 2 == 0)
            {
                // mesa de basalto lejana con su cascada
                int wide = r.Next(34, 58), top = (int)(H * .60) + r.Next(-8, 9);
                for (int cx = 0; cx < wide; cx += 6)
                {
                    int t = top + r.Next(0, 4) * 5 + Math.Abs(cx - wide / 2) / 3;
                    _mid.Rect(x + cx, t, 6, H - t, MidMid);
                    _mid.Rect(x + cx, t, 2, H - t, MidHi);
                    _mid.Rect(x + cx + 5, t, 1, H - t, MidLo);
                    _mid.Rect(x + cx, t - 1, 6, 2, MidGrass);
                    _mid.Rect(x + cx + 1, t + 1, 1, r.Next(1, 4), MidGrass);
                    for (int y = t + r.Next(7, 14); y < H; y += r.Next(9, 18)) _mid.Rect(x + cx, y, 5, 1, MidLo);
                }
                for (int i = r.Next(2, 4); i > 0; i--)
                {
                    int lx = x + r.Next(0, wide - 16), ly = top + r.Next(20, 44), len = r.Next(9, 18);
                    _mid.Rect(lx, ly, len, 2, MidGrass);
                    _mid.Rect(lx + 1, ly + 2, len - 2, 2, MidLo);
                    for (int j = 1; j < len; j += r.Next(2, 5)) _mid.Rect(lx + j, ly + 2, 1, r.Next(1, 5), MidGrass);
                }
                int fx = x + wide / 2;
                for (int y = top + 6; y < baseY; y++)
                {
                    _mid.Px(fx, y, MidFall);
                    if ((y / 3 & 1) == 0 || y > baseY - 8) _mid.Px(fx + 1, y, MidFall);
                }
                x += wide + r.Next(6, 22);
            }
            else
            {
                // agujas de cristal
                int cx = x + 14;
                Spike(_mid, cx - 9, H, 4, (int)(H * .29) + r.Next(0, 12), -3, Violet);
                Spike(_mid, cx + 11, H, 4, (int)(H * .25) + r.Next(0, 10), 4, Aqua);
                Spike(_mid, cx, H, 6, (int)(H * .45) + r.Next(-6, 14), r.Next(-2, 3), n % 4 == 1 ? Fuchsia : Violet);
                x += 34 + r.Next(10, 30);
            }
        }
        _mid.Rect(0, baseY, _mid.W, H - baseY, MidLo);
        for (int y = baseY - 10; y < H; y++)
            for (int i = 0; i < _mid.W; i++)
                if (PixelLienzo.Dither(i, y, Math.Min(.8, (y - baseY + 10) / 18.0))) _mid.Px(i, y, Mist);
    }

    /// <summary>Prisma de cristal: cara clara, cara oscura, arista brillante y borde.</summary>
    private static void Spike(PixelLienzo l, int x, int baseY, int half, int high, int lean, byte hue)
    {
        byte lite = hue, mid = (byte)(hue + 1), dark = (byte)(hue + 2);
        int tx = x + lean, ty = baseY - high, sy = ty + half * 3;
        int lx = x - half + lean * 4 / 5, rx = x + half + lean * 4 / 5;
        l.Poly(mid, tx, ty, rx, sy, x + half, baseY, x - half, baseY, lx, sy);
        l.Poly(dark, tx, ty, rx, sy, x + half, baseY, x + half / 3, baseY, tx + 1, sy + 2);
        l.Line(tx, ty + 1, tx - 1, sy + 2, lite);
        l.Line(tx - 1, sy + 2, x - half / 3, baseY, lite);
        l.Line(tx, ty, lx, sy, lite);
        l.Line(lx, sy, x - half, baseY, lite);
        l.Line(rx, sy, x + half, baseY, Ink);
        l.Line(tx + 1, ty + 1, rx, sy, Ink);
        l.Px(tx - 1, sy + 1, White);
    }

    private static PixelLienzo GemCluster(ref PixelRng r, int size)
    {
        var s = new PixelLienzo(size * 3, size * 2 + 4);
        ReadOnlySpan<byte> hues = stackalloc byte[] { Fuchsia, Violet, Aqua };
        int h = r.Next(0, 3), mx = s.W / 2, b = s.H;
        byte main = hues[h], other = hues[(h + 1) % 3];
        Spike(s, mx - size * 2 / 3, b, size / 4 + 1, size, -size / 2, other);
        Spike(s, mx + size * 2 / 3, b, size / 4 + 1, size * 4 / 5, size / 2, main);
        Spike(s, mx, b, size / 3 + 1, size * 7 / 4, r.Next(-2, 3), main);
        Spike(s, mx + size / 3, b, size / 5 + 1, size * 2 / 3, 2, other);
        return s;
    }

    /// <summary>Columna hexagonal de basalto con tapa de pasto.</summary>
    private void Column(int x, int top, int wide, bool back, ref PixelRng r)
    {
        var l = _cliffs;
        int lw = Math.Max(2, wide / 4), rw = Math.Max(2, wide / 3);
        byte hi = back ? RockMid : RockHi, mid = back ? RockLo : RockMid, lo = back ? RockDark : RockLo;
        if (back)
        {
            // fila de atrás: basalto quebrado en bisel, sin tapa (se lee como pared, no como columna suelta)
            int slant = r.Next(-4, 5);
            for (int i = 0; i < wide; i++)
            {
                int y = top + slant * i / wide;
                l.Rect(x + i, y, 1, H - y, i < lw ? mid : i < wide - rw ? lo : RockDark);
                l.Px(x + i, y, GrassLo);
                l.Px(x + i, y + 1, GrassDark);
                if (r.Next(0, 3) == 0) l.Rect(x + i, y + 2, 1, r.Next(1, 4), GrassDark);
            }
            for (int y = top + r.Next(10, 18); y < H; y += r.Next(10, 20)) l.Rect(x, y, wide - 1, 1, Ink);
            return;
        }
        l.Rect(x, top, lw, H - top, hi);
        l.Rect(x + lw, top, wide - lw - rw, H - top, mid);
        l.Rect(x + wide - rw, top, rw, H - top, lo);
        l.Rect(x + wide - 1, top, 1, H - top, Ink);
        // juntas: una grieta oscura y su filo iluminado debajo
        for (int y = top + r.Next(9, 18); y < H; y += r.Next(9, 20))
        {
            l.Rect(x, y, lw, 1, lo);
            l.Rect(x + lw, y + 1, wide - lw - rw, 1, RockDark);
            l.Rect(x + wide - rw, y, rw, 1, Ink);
            l.Rect(x + lw, y + 2, wide - lw - rw, 1, hi);
            if (r.Next(0, 3) == 0) { l.Px(x + lw + 1, y - 1, RockDark); l.Px(x + lw + 2, y - 2, RockDark); }
        }
        for (int i = 0; i < wide * 2; i++)   // grano de la piedra
        {
            int px = x + r.Next(lw, wide - 1), py = r.Next(top + 6, H);
            l.Px(px, py, px < x + wide - rw ? lo : RockDark);
        }
        // tapa: hexágono chato; el pasto se derrama en mechones por el canto
        int cx = x + wide / 2;
        l.Poly(GrassLo, x, top, x + lw, top - 2, x + wide - rw, top - 2, x + wide, top, x + wide - rw, top + 2, x + lw, top + 2);
        l.Line(x, top - 1, x + lw, top - 2, GrassHi);
        l.Line(x + lw, top - 2, x + wide - rw - 1, top - 2, Grass);
        l.Rect(x + 1, top - 1, wide - 3, 2, Grass);
        for (int i = 0; i < wide; i++)
        {
            int len = r.Next(0, 4) == 0 ? r.Next(5, 13) : r.Next(1, 4);
            for (int j = 0; j < len; j++)
                l.Px(x + i, top + 1 + j, j == 0 && i < wide - rw ? Grass : i < wide - rw && j < len - 2 ? GrassLo : GrassDark);
        }
        for (int i = r.Next(0, 3); i < wide - 1; i += r.Next(2, 6))
        {
            int tall = r.Next(1, 4);
            l.Rect(x + i, top - 2 - tall, 1, tall, Grass);
            l.Px(x + i, top - 3 - tall, GrassHi);
        }
        if (r.Next(0, 3) == 0) l.Px(x + r.Next(2, wide - 2), top - 1, r.Next(0, 2) == 0 ? Yellow : White);
        // enredadera o veta de cristal en la piedra
        if (r.Next(0, 4) == 0)
        {
            int vx = cx - 2, vy = top + 8, len = r.Next(10, 34);
            for (int j = 0; j < len; j++)
            {
                if (j % 3 == 0) vx += r.Next(-1, 2);
                l.Px(vx, vy + j, GrassDark);
                if (j % 4 == 1) l.Px(vx - 1, vy + j, GrassLo);
                if (j % 5 == 3) l.Px(vx + 1, vy + j, Grass);
            }
        }
        else if (r.Next(0, 3) == 0)
        {
            int vx = x + lw + r.Next(0, 2), vy = top + r.Next(14, 40);
            byte hue = (byte)(Fuchsia + 3 * r.Next(0, 3));
            l.Rect(vx, vy, 2, 4, (byte)(hue + 1)); l.Px(vx, vy - 1, hue); l.Px(vx, vy, White); l.Rect(vx + 2, vy + 1, 1, 4, (byte)(hue + 2));
        }
    }

    private void Waterfall(int x, int top, int wide, ref PixelRng r)
    {
        var l = _cliffs;
        int bottom = H - 22;
        for (int i = 0; i < wide; i++)
        {
            int phase = r.Next(0, 4);
            for (int y = top; y < bottom; y++)
                l.Px(x + i, y, (byte)(Water + ((y + phase + (y / 13 + i) % 2) / 2 & 3)));
        }
        for (int y = top; y < bottom; y++) { l.Px(x - 1, y, Ink); l.Px(x + wide, y, Ink); }
        for (int y = top + 3; y < bottom; y += r.Next(7, 13)) l.Rect(x + r.Next(0, wide - 1), y, 1, r.Next(2, 5), Foam);
        l.Rect(x - 1, top - 1, wide + 2, 2, Foam);
        l.Rect(x + 1, top + 1, wide - 2, 1, Foam);
        _falls.Add((x + wide / 2, bottom));
    }

    private void Bridge(int x0, int y0, int x1, int y1)
    {
        var l = _cliffs;
        int span = x1 - x0, sag = 7 + span / 12;
        int Deck(int i) => y0 + (y1 - y0) * i / span + (int)Math.Round(4.0 * sag * i * (span - i) / ((double)span * span));
        for (int i = 0; i <= span; i++)
        {
            int y = Deck(i);
            if (i % 4 != 3) { l.Px(x0 + i, y, Wood); l.Px(x0 + i, y + 1, Wood); l.Px(x0 + i, y + 2, WoodLo); }
            else l.Px(x0 + i, y + 1, Ink);
            l.Px(x0 + i, y - 7, Rope);
            if (i % 8 == 3) l.Line(x0 + i, y - 6, x0 + i, y - 1, WoodLo);
        }
        foreach (var (x, y) in new[] { (x0, y0), (x1 - 1, y1) })
        {
            l.Rect(x, y - 10, 2, 12, WoodLo);
            l.Rect(x, y - 10, 1, 12, Wood);
            l.Rect(x - 1, y - 14, 4, 4, Ink);   // farol
            l.Rect(x, y - 13, 2, 2, Yellow);
            l.Px(x, y - 13, White);
        }
    }

    private void BuildCliffs(PixelRng r)
    {
        _cliffs = new PixelLienzo(Math.Max(768, W + 130), H, true);
        int x = 12, prevRight = -1, prevTop = 0;
        var spans = new List<(int X0, int Y0, int X1, int Y1)>();
        for (int n = 0; x < _cliffs.W - 110; n++)
        {
            int cols = r.Next(5, 9), crown = H - r.Next(64, 88), start = x;
            if (n % 3 == 1) crown += 14;
            // fila de atrás, más alta y apagada
            for (int i = 1; i < cols - 1; i++) Column(x + i * 10 + 4, crown + (int)(Math.Abs(i - (cols - 1) / 2.0) * 7) - r.Next(9, 17), 10, true, ref r);
            var tops = new int[cols];
            for (int i = 0; i < cols; i++)
            {
                double edge = Math.Abs(i - (cols - 1) / 2.0) / cols;
                tops[i] = crown + (int)(edge * 34) + r.Next(-7, 9);
            }
            for (int i = 0; i < cols; i++) Column(x + i * 10, tops[i], i == cols - 1 ? 11 : r.Next(10, 13), false, ref r);
            int fall = 1 + r.Next(0, cols - 3);
            if (n % 3 != 2) Waterfall(x + fall * 10 + 2, Math.Max(tops[fall], tops[fall + 1]) + 1, r.Next(8, 13), ref r);
            if (n % 2 == 0) _socks.Add((x + (cols - 2) * 10 + 5, tops[cols - 2] - 3));
            // cristales en la cornisa y al pie
            int lip = (fall + 2) % cols;
            var small = GemCluster(ref r, 7);
            _gems.Add((x + lip * 10 + 5 - small.W / 2, tops[lip] - small.H + 1, small, r.Next(0, 100)));
            var big = GemCluster(ref r, r.Next(11, 16));
            int side = fall >= cols / 2 ? r.Next(0, 9) : cols * 10 - r.Next(0, 9);
            _gems.Add((x + side - big.W / 2, H - 17 - big.H, big, r.Next(0, 100)));

            if (prevRight >= 0) spans.Add((prevRight - 2, prevTop, start + 2, tops[0] - 1));
            x += cols * 10 + 1;
            prevRight = x; prevTop = tops[cols - 1] - 1;
            x += r.Next(34, 62);
        }
        spans.Add((prevRight - 2, prevTop, _cliffs.W + 14, H - 62));
        for (int i = 0; i < spans.Count; i += 2) Bridge(spans[i].X0, spans[i].Y0, spans[i].X1, spans[i].Y1);

        // río al pie del cañón
        for (int y = H - 22; y < H; y++)
            for (int i = 0; i < _cliffs.W; i++)
            {
                if (_cliffs.Get(i, y) != 0 && y < H - 20) continue;
                int wave = (i + y * 7 + (int)(6 * Math.Sin(i * .11 + y))) / 5;
                _cliffs.Px(i, y, y == H - 22 ? Foam : y % 3 == 0 && (wave & 3) != 0 ? (byte)(Water + (wave & 3) - 1) : y < H - 17 ? Deep : DeepLo);
            }
    }

    private void BuildRail()
    {
        _rail = new PixelLienzo((W / 64 + 2) * 64, H, true);
        int y = H - 13;
        for (int x = 0; x < _rail.W; x++)
        {
            _rail.Px(x, y - 1, RailGlow);
            _rail.Px(x, y, RailCore);
            _rail.Px(x, y + 1, x % 16 < 10 ? RailCore : RailGlow);
            _rail.Px(x, y + 2, Ink);
            _rail.Px(x, y + 3, MetalHi);
            _rail.Px(x, y + 4, Metal);
            _rail.Px(x, y + 5, Ink);
            if (PixelLienzo.Dither(x, y - 2, .5)) _rail.Px(x, y - 2, RailGlow);
        }
        for (int x = 0; x < _rail.W; x += 64)
        {
            _rail.Rect(x, y + 3, 6, H - y - 3, Metal);
            _rail.Rect(x, y + 3, 1, H - y - 3, MetalHi);
            _rail.Rect(x + 5, y + 3, 1, H - y - 3, Ink);
            _rail.Line(x + 6, y + 6, x + 16, H, Metal);
            _rail.Line(x - 1, y + 6, x - 11, H, Metal);
            _rail.Rect(x + 1, y - 2, 4, 6, Ink);
            _rail.Rect(x + 2, y - 1, 2, 3, Yellow);
            _rail.Px(x + 2, y - 1, White);
        }
    }

    private void BuildFront(PixelRng r)
    {
        _front = new PixelLienzo(Math.Max(720, W + 50), H, true);
        for (int x = 30; x < _front.W - 70; x += r.Next(110, 190))
        {
            int wide = r.Next(30, 56), high = r.Next(9, 15);
            _front.Poly(Front, x, H, x + 4, H - high * 2 / 3, x + wide / 3, H - high, x + wide * 2 / 3, H - high * 3 / 4, x + wide, H);
            _front.Poly(FrontLo, x + wide / 3, H - high, x + wide * 2 / 3, H - high * 3 / 4, x + wide, H, x + wide / 2, H);
            _front.Line(x + 4, H - high * 2 / 3, x + wide / 3, H - high, FrontHi);
            for (int i = 0; i < 14; i++)
            {
                int gx = x + 3 + r.Next(0, wide - 8), gy = H - high * 3 / 4 + r.Next(-2, 3);
                _front.Line(gx, gy, gx + r.Next(-3, 4), gy - r.Next(3, 9), i % 3 == 0 ? FrontHi : Front);
            }
        }
    }

    // ---------- por cuadro ----------
    private static readonly byte[] BirdColor = { Bird };
    private static readonly string[][] BirdFrames =
    {
        new[] { "x.....x", ".x...x.", "..xxx.." },
        new[] { ".......", "xxxxxxx", "...x..." },
        new[] { "..xxx..", ".x.x.x.", "x.....x" },
    };

    private static int Mod(int a, int b) => ((a % b) + b) % b;

    public void Draw(Lienzo c, double w, double h, double t)
    {
        if (_dpi != c.Dpi) Build(c.Dpi);
        double night = SetPalette(t), day = t % 90;
        var f = _frame;
        Array.Copy(_sky.P, f.P, f.P.Length);

        // estrellas y aurora
        if (night > 0)
        {
            foreach (var (x, y, s) in _stars)
            {
                if (s > night * 100) continue;
                bool bright = s < 12 && Math.Sin(t * 1.3 + s) > .4;
                f.Px(x, y, White);
                if (bright) { f.Px(x - 1, y, FarSnowLo); f.Px(x + 1, y, FarSnowLo); f.Px(x, y - 1, FarSnowLo); f.Px(x, y + 1, FarSnowLo); }
            }
            Aurora(t, night);
        }

        // sol de día, luna de noche: bajan y suben con la hora
        bool moon = day >= 41 && day < 67;
        double arc = moon ? (day - 41) / 26 : ((day + 90 - 67) % 90) / 64;
        int dx = (int)(W * (.52 + .40 * arc)), dy = (int)(H * (.88 - .74 * Math.Sin(Math.Clamp(arc, 0, 1) * Math.PI)));   // sale y se pone detrás de las sierras
        f.Ellipse(dx, dy, 9, 9, DiscLo);
        f.Ellipse(dx - 1, dy - 1, 7, 7, Disc);
        if (moon) { f.Ellipse(dx + 2, dy - 2, 2, 2, DiscLo); f.Ellipse(dx - 4, dy + 2, 1, 1, DiscLo); f.Px(dx + 3, dy + 4, DiscLo); }

        f.Scroll(_clouds, (int)(t * 2));
        f.Scroll(_far, (int)(t * 3.5));
        f.Scroll(_mid, (int)(t * 7));
        Birds(t);

        int scroll = (int)(t * 12);
        f.Scroll(_cliffs, scroll);

        foreach (var (fx, fy) in _falls)
        {
            int x = Mod(fx - scroll + 40, _cliffs.W) - 40;
            if (x > W + 20) continue;
            for (int i = 0; i < 11; i++)
            {
                double p = (t * 1.4 + i * .37) % 1;
                int px = x + (i - 5) * 2 + (int)((i - 5) * p * 2), py = fy + 1 - (int)(Math.Sin(p * Math.PI) * (3 + i % 3 * 2));
                int rad = p < .5 ? 2 : 1;
                f.Ellipse(px, py, rad, rad - 1, p < .6 ? Foam : Mist);
            }
        }

        foreach (var (sx, sy) in _socks)
        {
            int x = Mod(sx - scroll + 40, _cliffs.W) - 40;
            if (x > W + 30) continue;
            f.Rect(x, sy - 20, 1, 20, MetalHi);
            f.Rect(x + 1, sy - 20, 1, 20, Ink);
            f.Line(x, sy - 19, x + 6, sy - 19, Rope);
            f.Line(x, sy - 19, x + 6, sy - 12, Rope);
            for (int i = 0; i < 17; i++)   // cono: boca abierta, cola fina que cae y ondea
            {
                int half = (int)Math.Round(4 - i * 3 / 16.0);
                int y = sy - 15 + (int)Math.Round(Math.Sin(t * 6 - i * .55 + sx) * i / 10.0 + i * i / 26.0);
                f.Rect(x + 6 + i, y - half, 1, half * 2 + 1, (i / 3 & 1) == 0 ? Orange : SockB);
                if (i is > 0 and < 3) f.Rect(x + 6 + i, y - half + 1, 1, half * 2 - 1, i == 1 ? Ink : SockA);
                f.Px(x + 6 + i, y - half - 1, Ink);
                f.Px(x + 6 + i, y + half + 1, Ink);
            }
        }

        // cometa del riel: cada 28 s
        double ev = t % 28;
        int comet = ev < 2.8 ? (int)(-30 + (W + 250) * ev / 2.8) : -1000;   // sale entero, con estela y líneas

        foreach (var (gx, gy, sprite, seed) in _gems)
        {
            int x = Mod(gx - scroll + 60, _cliffs.W) - 60;
            if (x > W) continue;
            bool near = Math.Abs(x + sprite.W / 2 - comet + 20) < 46;
            f.Draw(sprite, x + (near ? (int)(t * 20) % 2 * 2 - 1 : 0), gy);
            double p = (t * .45 + seed * .137) % 1;
            if (p < .18 || near) Sparkle(x + sprite.W / 2 + seed % 5 - 2, gy + 5 + seed % 7, near || p > .05 && p < .13 ? 3 : 1);
        }

        f.Scroll(_rail, (int)(t * 26));
        if (comet > -1000) Comet(comet, H - 13, t);
        f.Scroll(_front, (int)(t * 34));

        f.Present(c, _pal, _scale);
    }

    private void Sparkle(int x, int y, int arm)
    {
        for (int i = 1; i <= arm; i++)
        {
            byte col = i == arm && arm > 1 ? FarSnowLo : White;
            _frame.Px(x - i, y, col); _frame.Px(x + i, y, col); _frame.Px(x, y - i, col); _frame.Px(x, y + i, col);
        }
        _frame.Px(x, y, White);
    }

    private void Aurora(double t, double night)
    {
        for (int band = 0; band < 2; band++)
            for (int x = 0; x < W; x++)
            {
                double a = x * .014 + band * 2.4;
                int bottom = (int)(H * (.27 + band * .15) + 12 * Math.Sin(a + t * .17) + 5 * Math.Sin(a * 2.1 - t * .23));
                double ray = .5 + .5 * Math.Sin(x * .41 + 3 * Math.Sin(x * .09 + t * .5) + band * 2);   // pliegues de la cortina
                int len = (int)(20 + 18 * ray);
                double strength = night * (.45 + .4 * Math.Sin(a * 1.7 - t * .13)) * (.6 + .4 * ray);
                for (int j = 0; j < len; j++)
                {
                    double k = (double)j / len;   // 0 abajo (borde nítido) → 1 arriba (se deshace)
                    if (PixelLienzo.Dither(x, bottom - j, strength * (1.15 - k)))
                        _frame.Px(x, bottom - j, k < .12 ? AuroraA : k < .5 ? AuroraB : AuroraC);
                }
            }
        _pal[AuroraA] = 0xFF5CFFC0; _pal[AuroraB] = 0xFF249E9C; _pal[AuroraC] = 0xFF5C3C9C;
    }

    private void Birds(double t)
    {
        for (int flock = 0; flock < 2; flock++)
        {
            int span = W + 260 + flock * 140;
            int lead = (int)((t * (15 - flock * 4) + 180 + flock * 310) % span) - 80;
            int baseY = (int)(H * (.56 - flock * .2) + 5 * Math.Sin(t * .7 + flock));
            for (int i = 0; i < 7 - flock * 2; i++)
            {
                int row = (i + 1) / 2, side = i % 2 == 0 ? 1 : -1;
                int frame = (int)(t * 6 + i * 1.3) % 4;
                _frame.Sprite(lead - row * 11, baseY + side * row * 5, BirdFrames[frame == 3 ? 1 : frame], "x", BirdColor);
            }
        }
    }

    private void Comet(int x, int y, double t)
    {
        var f = _frame;
        for (int i = 0; i < 110; i++)
        {
            double k = 1 - i / 110.0;
            int half = (int)(k * k * 4 + .5);
            for (int j = -half; j <= half; j++)
                if (PixelLienzo.Dither(x - i, y + j, k * 1.3))
                    f.Px(x - i, y + j, Math.Abs(j) > half / 2 ? i < 50 ? Orange : SockA : i < 30 ? White : Yellow);
        }
        f.Ellipse(x, y, 7, 6, Orange);
        f.Ellipse(x + 1, y, 5, 4, Yellow);
        f.Ellipse(x + 2, y, 3, 2, White);
        Sparkle(x + 3, y, 9);
        // líneas de velocidad
        for (int i = 0; i < 9; i++)
        {
            int ly = y - 30 + i * 6 + (i > 4 ? 6 : 0), len = 14 + (i * 37 + (int)(t * 8)) % 26;
            f.Rect(x - 40 - (i * 53) % 90 - len, ly, len, 1, i % 3 == 0 ? Yellow : RailCore);
        }
    }
}
