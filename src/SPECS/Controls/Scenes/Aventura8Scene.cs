namespace Specs.Controls;

/// <summary>
/// «Aventura 8-Bit»: valle de cultivos en franjas, molinos, río con un vapor, pueblo, puente, ovejas, girasoles
/// y globos. Colores planos; las aspas, las olas y las ovejas se mueven por cuadros, como en los 8 bits.
/// </summary>
internal sealed class Aventura8Scene : ISkinScene
{
    private const byte Ink = 1, White = 2, Sky = 3, CloudShade = 4, Far = 5, FarDark = 6,
        Grass = 7, GrassDark = 8, GrassLight = 9, Wheat = 10, WheatDark = 11, Soil = 12, SoilDark = 13,
        Roof = 14, RoofDark = 15, Wall = 16, WallShade = 17, Stone = 18, StoneDark = 19,
        Water = 20, WaterLight = 21, WaterDark = 22, Yellow = 23;

    private static readonly uint[] Palette = new[]
    {
        "#000000", "#1B2340", "#FFFFFF", "#8FD3FF", "#C8E2FA", "#86AEDC", "#668CC2",
        "#5BC24A", "#2F8A45", "#A8E05A", "#FFCF5C", "#D99A38", "#C0703E", "#8A4A36",
        "#E2513A", "#A6303A", "#FFF1D2", "#DDBB8E", "#BDB8CC", "#817C9E",
        "#3D8BE0", "#8CCBF8", "#2C66BC", "#FFE445",
    }.Select(PixelLienzo.Rgb).ToArray();

    private double _w, _h, _dpi;
    private int _scale, W, H;
    private PixelLienzo _frame = null!, _clouds = null!, _far = null!, _hills = null!, _town = null!, _near = null!;
    private readonly PixelLienzo[] _balloons = new PixelLienzo[5], _small = new PixelLienzo[5];
    private readonly List<(int X, int Y, int Size, int Seed)> _mills = new();
    private readonly List<(int X, int Y, int Seed)> _sheep = new(), _flowers = new(), _chimneys = new();
    private readonly Dictionary<int, PixelLienzo[]> _sails = new();

    public void Resize(double w, double h) { _w = w; _h = h; _dpi = 0; }

    public void Still(Lienzo c, double w, double h) { }

    private void Build(double dpi)
    {
        _dpi = dpi;
        _scale = Math.Max(1, (int)(_h * dpi / 144));
        W = (int)Math.Ceiling(_w * dpi / _scale);
        H = (int)Math.Ceiling(_h * dpi / _scale);
        _frame = new PixelLienzo(W, H);
        _mills.Clear(); _sheep.Clear(); _flowers.Clear(); _chimneys.Clear(); _sails.Clear();
        BuildClouds(new PixelRng(8));
        BuildFar(new PixelRng(15));
        BuildHills(new PixelRng(29));
        BuildTown(new PixelRng(52));
        BuildNear(new PixelRng(64));
        (byte A, byte B)[] cloth = { (Roof, White), (Yellow, Roof), (WaterDark, White), (GrassDark, Yellow), (RoofDark, Wheat) };
        for (int i = 0; i < 5; i++)
        {
            _balloons[i] = Balloon(11, cloth[i].A, cloth[i].B, i % 3);
            _small[i] = Balloon(7, cloth[(i + 1) % 5].A, cloth[(i + 1) % 5].B, (i + 1) % 3);
        }
        foreach (int size in new[] { 11, 16, 23 }) _sails[size] = Sails(size);
    }

    // ---------- capas ----------

    private void BuildClouds(PixelRng r)
    {
        _clouds = new PixelLienzo(Math.Max(420, W + 60), H, true);
        for (int x = 10, n = 0; x < _clouds.W - 60; n++)
        {
            int y = (int)(H * (n % 3 == 0 ? .16 : n % 3 == 1 ? .46 : .30)) + r.Next(-5, 6), big = r.Next(5, 9);
            _clouds.Ellipse(x + big, y - 2, big, big * 2 / 3, White);
            _clouds.Ellipse(x + big * 2 + 3, y - big / 2 - 1, big + 1, big, White);
            _clouds.Ellipse(x + big * 3 + 7, y - 1, big - 1, big / 2 + 1, White);
            _clouds.Rect(x, y - 1, big * 4 + 6, 4, White);
            _clouds.Rect(x + 2, y + 3, big * 4 + 2, 1, CloudShade);
            _clouds.Rect(x + big, y + 1, big, 1, CloudShade);
            _clouds.Rect(x + big * 2 + 4, y, big + 2, 1, CloudShade);
            x += big * 4 + r.Next(40, 80);
        }
    }

    private void BuildFar(PixelRng r)
    {
        _far = new PixelLienzo(Math.Max(400, W + 40), H, true);
        int baseY = H - 62;
        for (int x = 0; x < _far.W - 30; x += r.Next(40, 68))
        {
            int high = r.Next(22, 40), top = baseY - high, half = high * 5 / 4;
            _far.Poly(Far, x - half, baseY, x, top, x + half, baseY);
            _far.Poly(FarDark, x, top, x + half, baseY, x + half / 3, baseY, x + 1, top + high / 2, x + 4, top + high / 3);
            int s = high / 3;
            _far.Poly(White, x, top, x - s * 5 / 4, top + s, x - s / 2, top + s - 2, x, top + s + 2, x + s / 3, top + s - 3, x + s * 5 / 4, top + s);
            _far.Poly(CloudShade, x, top, x + s * 5 / 4, top + s, x + s / 3, top + s - 3, x + 2, top + s / 2);
        }
        _far.Rect(0, baseY, _far.W, H - baseY, Far);
    }

    /// <summary>Lomas suaves que cierran el ciclo: senos con períodos enteros en el ancho de la capa.</summary>
    private static int Ridge(int x, int width, int y, double a, double b, double phase)
    {
        double u = x * Math.PI * 2 / width;
        return y + (int)Math.Round(a * Math.Sin(u * Math.Round(width / 150.0) + phase) + b * Math.Sin(u * Math.Round(width / 67.0) + phase * 3));
    }

    private void BuildHills(PixelRng r)
    {
        _hills = new PixelLienzo(Math.Max(600, W + 60), H, true);
        Fields(H - 68, 8, 4, 1.0, ref r);
        Fields(H - 52, 7, 3, 4.1, ref r);
    }

    /// <summary>Una loma repartida en parcelas; las franjas siguen la curva del terreno.</summary>
    private void Fields(int y0, double a, double b, double phase, ref PixelRng r)
    {
        var l = _hills;
        int x = 0, kind = r.Next(0, 4);
        for (int i = 0; i < l.W; i++)   // base: sin rendijas entre parcelas
        {
            int top = Ridge(i, l.W, y0, a, b, phase);
            l.Rect(i, top, 1, H - top, Grass);
        }
        while (x < l.W)
        {
            int wide = r.Next(34, 70), skew = r.Next(-9, 10);
            if (l.W - x - wide < 30) wide = l.W - x;
            (byte A, byte B) c = kind switch
            {
                0 => (Wheat, WheatDark), 1 => (Grass, GrassDark), 2 => (GrassLight, Grass), _ => (Soil, SoilDark),
            };
            for (int i = x - 9; i < x + wide + 9; i++)
            {
                int top = Ridge((i + l.W) % l.W, l.W, y0, a, b, phase);
                for (int y = top; y < H; y++)
                {
                    int u = i - (y - top) * skew / 30;   // límite de parcela en diagonal
                    if (u < x || u >= x + wide) continue;
                    int d = y - top;
                    byte col = kind == 1
                        ? d > 3 && (i + d / 4 * 3) % 7 == 0 && d % 4 == 0 ? GrassDark : Grass
                        : d % 5 is 3 or 4 && d % 5 != 4 ? c.B : c.A;
                    if (u == x) col = GrassDark;
                    if (d == 0) col = kind == 1 ? GrassLight : c.B;
                    l.Px(i, y, col);
                }
            }
            // árboles en los lindes
            int tx = x + r.Next(4, 12);
            for (int k = r.Next(0, 4); k > 0; k--, tx += r.Next(7, 10))
                Tree(l, tx, Ridge(tx % l.W, l.W, y0, a, b, phase) + 3, r.Next(0, 3) == 0, true);
            if (kind is 0 or 3)
                for (int i = r.Next(1, 3), hx = x + r.Next(10, 18); i > 0; i--, hx += r.Next(14, 22))
                {
                    int hy = Ridge(hx % l.W, l.W, y0, a, b, phase) + 8;
                    l.Ellipse(hx, hy, 4, 3, Ink);
                    l.Ellipse(hx, hy, 3, 2, Wheat);
                    l.Rect(hx - 4, hy + 1, 9, 3, Ink);
                    l.Rect(hx - 3, hy + 1, 7, 2, WheatDark);
                    l.Px(hx - 1, hy - 1, Yellow); l.Px(hx, hy - 2, Yellow);
                }
            x += wide;
            kind = (kind + r.Next(1, 4)) % 4;
        }
    }

    private static void Tree(PixelLienzo l, int x, int y, bool cypress, bool small = false)
    {
        if (small)
        {
            l.Rect(x, y - 2, 1, 3, SoilDark);
            if (cypress) l.Ellipse(x, y - 6, 1, 4, GrassDark);
            else { l.Ellipse(x, y - 4, 3, 3, GrassDark); l.Ellipse(x - 1, y - 5, 1, 1, Grass); }
            return;
        }
        l.Rect(x, y - 3, 2, 4, SoilDark);
        if (cypress)
        {
            l.Ellipse(x, y - 10, 2, 7, GrassDark);
            l.Rect(x - 1, y - 13, 1, 5, Grass);
        }
        else
        {
            l.Ellipse(x, y - 7, 5, 5, Ink);
            l.Ellipse(x, y - 7, 4, 4, GrassDark);
            l.Ellipse(x - 1, y - 8, 2, 2, Grass);
        }
    }

    private void Tower(int x, int y, int size)
    {
        var l = _town;
        int high = size * 3 / 2 + 3, bot = size / 3 + 3, top = bot * 2 / 3;
        l.Poly(Ink, x - bot - 1, y, x - top - 1, y - high, x + top + 2, y - high, x + bot + 2, y);
        l.Poly(Wall, x - bot, y, x - top, y - high, x + top + 1, y - high, x + bot + 1, y);
        l.Poly(WallShade, x + 1, y - high, x + top + 1, y - high, x + bot + 1, y, x + 2, y);
        l.Poly(Ink, x - top - 2, y - high + 1, x, y - high - top - 3, x + 1, y - high - top - 3, x + top + 3, y - high + 1);
        l.Poly(Roof, x - top, y - high, x, y - high - top - 1, x + 1, y - high - top - 1, x + top + 1, y - high);
        l.Poly(RoofDark, x + 1, y - high - top - 1, x + top + 1, y - high, x + 2, y - high);
        l.Rect(x - 1, y - 6, 4, 6, SoilDark);
        l.Px(x, y - 7, SoilDark); l.Px(x + 1, y - 7, SoilDark);
        if (size > 12) { l.Rect(x - 1, y - high / 2 - 3, 3, 4, Ink); l.Px(x, y - high / 2 - 2, WaterLight); }
        _mills.Add((x, y - high + 2, size, x * 7 % 4));
    }

    private void House(int x, int y, int wide, int high, bool tall, ref PixelRng r)
    {
        var l = _town;
        int roof = wide / 3 + 2;
        l.Rect(x - 1, y - high, wide + 2, high, Ink);
        l.Rect(x, y - high, wide, high, Wall);
        l.Rect(x + wide * 2 / 3, y - high, wide - wide * 2 / 3, high, WallShade);
        if (r.Next(0, 2) == 0)
        {
            int cx = x + wide - 5;
            l.Rect(cx - 1, y - high - roof - 1, 5, roof, Ink);
            l.Rect(cx, y - high - roof, 3, roof, StoneDark);
            _chimneys.Add((cx + 1, y - high - roof - 2, r.Next(0, 100)));
        }
        l.Poly(Ink, x - 3, y - high + 1, x + wide / 4, y - high - roof - 1, x + wide * 3 / 4, y - high - roof - 1, x + wide + 3, y - high + 1);
        l.Poly(Roof, x - 1, y - high, x + wide / 4 + 1, y - high - roof, x + wide * 3 / 4, y - high - roof, x + wide + 1, y - high);
        for (int j = y - high - roof + 2; j < y - high; j += 3)
            for (int i = x - 2; i < x + wide + 2; i++)
                if (l.Get(i, j) == Roof) l.Px(i, j, RoofDark);
        // puerta a un costado y ventanas con postigos y cruz (simétricas parecerían una cara)
        bool left = r.Next(0, 2) == 0;
        int door = left ? x + 2 : x + wide - 6;
        l.Rect(door, y - 7, 4, 7, SoilDark);
        l.Rect(door + 1, y - 6, 2, 6, Soil);
        l.Px(door + 2, y - 3, Yellow);
        byte shutter = r.Next(0, 2) == 0 ? GrassDark : WaterDark;
        for (int i = left ? x + 9 : x + 3; i + 6 <= (left ? x + wide : door - 1); i += 9)
        {
            int j = y - high + 3;
            l.Rect(i, j, 6, 5, shutter);
            l.Rect(i + 1, j, 4, 5, Ink);
            l.Rect(i + 2, j + 1, 2, 3, Yellow);
            l.Px(i + 2, j + 2, SoilDark); l.Px(i + 3, j + 2, SoilDark);
            l.Rect(i, j + 5, 6, 1, SoilDark);
            l.Px(i + 1, j + 4, Roof); l.Px(i + 4, j + 4, Roof);
            if (tall) { l.Rect(i + 1, j + 8, 4, 4, Ink); l.Rect(i + 2, j + 9, 2, 2, Yellow); l.Rect(i, j + 12, 6, 1, SoilDark); }
        }
        l.Rect(x, y - 1, wide, 1, StoneDark);
    }

    private void StoneBridge(int x, int wide)
    {
        var l = _town;
        int deck = H - 39, water = H - 24;
        int arches = wide / 26, span = wide / arches;
        for (int i = 0; i <= wide; i++)
        {
            double u = i / (double)wide;
            int top = deck - (int)Math.Round(7 * Math.Sin(u * Math.PI));
            double a = (i % span - span / 2.0) / (span / 2.0 - 3);
            int under = Math.Abs(a) < 1 && i < arches * span ? water - (int)Math.Round((water - top - 6) * Math.Sqrt(1 - a * a)) : water + 2;
            for (int y = top; y < under; y++)
            {
                byte col = y < top + 2 ? Stone : (y - top) % 4 == 0 || (i + (y - top) / 4 * 3) % 8 == 0 ? StoneDark : Stone;
                l.Px(x + i, y, col);
            }
            l.Px(x + i, top - 1, Ink);
            if (under < water) { l.Px(x + i, under, Ink); l.Px(x + i, under - 1, White); }
            else { l.Px(x + i, water + 1, WaterDark); l.Px(x + i, water + 2, Ink); }
            if (i % 6 == 0) { l.Rect(x + i, top - 4, 2, 3, StoneDark); l.Px(x + i, top - 5, Ink); }
            l.Px(x + i, top - 3, Stone);
        }
    }

    private void BuildTown(PixelRng r)
    {
        _town = new PixelLienzo(Math.Max(720, W + 130), H, true);
        var l = _town;
        int bank = H - 30, x = 0;
        // ribera: pasto con borde de piedra hasta el agua; se corta donde entra un brazo del río bajo el puente
        var gaps = new List<(int X, int W)> { (l.W * 22 / 100, 80), (l.W * 70 / 100, 54) };
        for (int i = 0; i < l.W; i++)
        {
            if (gaps.Exists(g => i >= g.X && i < g.X + g.W)) continue;
            int edge = gaps.Exists(g => i >= g.X - 4 && i < g.X + g.W + 4) ? 3 : 0;
            int top = Ridge(i, l.W, H - 39, 1, 1, 2) + edge;
            l.Px(i, top, GrassLight);
            for (int y = top + 1; y < bank; y++) l.Px(i, y, (i * 3 + y * 5) % 17 == 0 ? GrassDark : Grass);
            l.Px(i, bank - 2, GrassDark);
            l.Rect(i, bank - 1, 1, 3, i % 7 == 0 ? StoneDark : Stone);
            l.Px(i, bank + 2, Ink);
        }
        foreach (var g in gaps) StoneBridge(g.X - 6, g.W + 12);

        // caseríos y molinos repartidos en los tramos de tierra
        bool Land(int a, int b) => !gaps.Exists(g => b > g.X - 8 && a < g.X + g.W + 8);
        int[] sizes = { 23, 11, 16 };
        for (int n = 0; x < l.W - 40; n++)
        {
            if (n % 3 == 0)
            {
                int size = sizes[n / 3 % 3];
                if (Land(x, x + size * 2)) { Tower(x + size, H - 35, size); x += size * 2 + 4; continue; }
            }
            int wide = r.Next(16, 26), high = r.Next(0, 4) == 0 ? 20 : r.Next(11, 15);
            if (!Land(x, x + wide)) { x += 8; n--; continue; }
            if (r.Next(0, 4) == 0) { Tree(l, x + 5, H - 34, r.Next(0, 2) == 0); x += 12; }
            else
            {
                House(x + 2, H - 34 + r.Next(0, 2), wide, high, high > 16, ref r);
                x += wide + r.Next(5, 9);
            }
        }
    }

    private void BuildNear(PixelRng r)
    {
        _near = new PixelLienzo(Math.Max(540, W + 70), H, true);
        var l = _near;
        for (int x = 0; x < l.W; x++)
        {
            int top = Ridge(x, l.W, H - 12, 2, 1, 5);
            l.Px(x, top - 1, Ink);
            l.Px(x, top, GrassLight); l.Px(x, top + 1, GrassLight);
            for (int y = top + 2; y < H; y++) l.Px(x, y, y > H - 5 ? GrassDark : Grass);
            if (x % 5 == 0) l.Px(x, top - 2, GrassLight);
        }
        // cerco, matas y flores
        for (int x = 0; x < l.W; x += r.Next(100, 150))
        {
            for (int i = 0; i < 40; i += 9)
            {
                int y = Ridge((x + i) % l.W, l.W, H - 12, 2, 1, 5);
                l.Rect(x + i - 1, y - 5, 4, 8, Ink);
                l.Rect(x + i, y - 4, 2, 6, Wall);
                if (i < 36) { l.Rect(x + i + 2, y - 3, 7, 1, WallShade); l.Rect(x + i + 2, y, 7, 1, WallShade); }
            }
        }
        for (int i = 0; i < l.W / 5; i++)
        {
            int x = r.Next(0, l.W), y = r.Next(H - 8, H - 1);
            byte col = r.Next(0, 3) switch { 0 => White, 1 => Yellow, _ => Roof };
            l.Px(x, y - 1, col); l.Px(x - 1, y, col); l.Px(x + 1, y, col); l.Px(x, y + 1, GrassDark);
        }
        for (int x = 30; x < l.W - 40;)
        {
            for (int i = r.Next(2, 4); i > 0; i--, x += r.Next(16, 24))
                _sheep.Add((x, Ridge(x % l.W, l.W, H - 12, 2, 1, 5) + 3 + r.Next(0, 3), r.Next(0, 100)));
            x += 10;
            for (int i = r.Next(3, 7); i > 0; i--, x += r.Next(8, 12))
                _flowers.Add((x, H + r.Next(-1, 3), r.Next(0, 100)));
            x += r.Next(12, 34);
        }
    }

    // ---------- sprites ----------

    private static readonly string[][] Sheep =
    {
        new[]
        {
            "............k.k..",
            "...kk.kk...kkkk..",
            "..kwwkwwkkkkkwkk.",
            ".kwwwwwwwwkkkkkk.",
            "kwwwwwwwwwwkkkk..",
            "kwwwwwwwwwwwk....",
            "kswwwwwwwwwsk....",
            ".kssswwssssk.....",
            "..kkkssskkk......",
            "...kk...kk.......",
            "...kk...kk.......",
        },
        new[]
        {
            ".................",
            "...kk.kk.........",
            "..kwwkwwkk.......",
            ".kwwwwwwwwk......",
            "kwwwwwwwwwwk.....",
            "kwwwwwwwwwwkkk...",
            "kswwwwwwwwkkkkk..",
            ".kssswwsssk.kwkk.",
            "..kkkssskkk.kkkk.",
            "...kk...kk....kk.",
            "...kk...kk.......",
        },
    };

    private static readonly string[] Sunflower =
    {
        "...yy.yy...",
        "..yyyyyyy..",
        ".yyodddoyy.",
        "..ydddddy..",
        ".yydddddyy.",
        "..yodddoy..",
        "..yyyyyyy..",
        "...yy.yy...",
    };

    private static PixelLienzo Balloon(int rad, byte a, byte b, int pattern)
    {
        var s = new PixelLienzo(rad * 2 + 3, rad * 3 + 8);
        int cx = rad + 1, cy = rad + 1;
        for (int y = -rad; y <= rad * 8 / 5; y++)
        {
            double half = y <= 0 ? Math.Sqrt(rad * rad - y * y) + .4 : rad * Math.Cos(y / (rad * 1.6) * 1.2) + .4;
            int hw = (int)half;
            for (int x = -hw; x <= hw; x++)
            {
                double u = Math.Asin(Math.Clamp(x / (half + .01), -1, 1));   // gajos que envuelven el volumen
                byte col = pattern switch
                {
                    0 => ((int)Math.Floor(u * 2.6 + 10) & 1) == 0 ? a : b,
                    1 => Math.Abs(y - (Math.Abs((x + 40) % 6 - 3) - 1)) <= rad / 5 || y > rad ? b : a,
                    _ => ((y + 40) / (rad / 2) & 1) == 0 ? a : b,
                };
                if (x < -hw / 3 && y < -rad / 3 && x * x + y * y < rad * rad * 2 / 3 && (x + y) % 2 == 0 && y > -rad + 2) col = White;
                s.Px(cx + x, cy + y, Math.Abs(x) == hw || y == -rad ? Ink : col);
            }
        }
        int low = cy + rad * 8 / 5;
        int mouth = (int)(rad * Math.Cos(8.0 / 5 / 1.6 * 1.2));
        s.Line(cx - mouth, low, cx - 2, low + 4, Ink);
        s.Line(cx + mouth, low, cx + 2, low + 4, Ink);
        s.Rect(cx - 3, low + 4, 7, 4, Ink);
        s.Rect(cx - 2, low + 5, 5, 2, Soil);
        return s;
    }

    /// <summary>Cuatro cuadros de aspas enrejadas (cubren un cuarto de vuelta).</summary>
    private static PixelLienzo[] Sails(int size)
    {
        var frames = new PixelLienzo[4];
        for (int f = 0; f < 4; f++)
        {
            var s = frames[f] = new PixelLienzo(size * 2 + 5, size * 2 + 5);
            int c = size + 2;
            for (int k = 0; k < 4; k++)
            {
                double a = (k + f / 4.0) * Math.PI / 2 + .2, dx = Math.Cos(a), dy = Math.Sin(a);
                double px = -dy, py = dx, wide = size * .3;
                int X(double r, double o) => c + (int)Math.Round(dx * r + px * o);
                int Y(double r, double o) => c + (int)Math.Round(dy * r + py * o);
                s.Poly(White, X(size * .28, 0), Y(size * .28, 0), X(size, 0), Y(size, 0), X(size, wide), Y(size, wide), X(size * .28, wide), Y(size * .28, wide));
                s.Line(X(size * .28, wide), Y(size * .28, wide), X(size, wide), Y(size, wide), SoilDark);
                for (double q = .28; q <= 1.01; q += .24) s.Line(X(size * q, 0), Y(size * q, 0), X(size * q, wide), Y(size * q, wide), SoilDark);
                s.Line(c, c, X(size + 1, 0), Y(size + 1, 0), Ink);
            }
            s.Ellipse(c, c, 2, 2, Ink);
            s.Px(c, c, Yellow);
        }
        return frames;
    }

    // ---------- por cuadro ----------
    private static readonly byte[] DuckColors = { Ink, White, Roof, CloudShade };
    private static readonly byte[] FlowerColors = { Yellow, WheatDark, SoilDark };
    private static readonly byte[] SheepColors = { Ink, White, CloudShade };

    private static int Mod(int a, int b) => ((a % b) + b) % b;

    /// <summary>Posición en pantalla de algo de una capa desplazada, con margen para los que asoman.</summary>
    private static int OnScreen(int x, int scroll, int width) => Mod(x - scroll + 50, width) - 50;

    public void Draw(Lienzo c, double w, double h, double t)
    {
        if (_dpi != c.Dpi) Build(c.Dpi);
        var f = _frame;
        Array.Fill(f.P, Sky);

        // sol
        int sx = (int)(W * .84), sy = (int)(H * .14);
        f.Ellipse(sx, sy, 9, 9, Yellow);
        f.Ellipse(sx - 2, sy - 2, 4, 4, White);
        int beat = (int)(t * 1.5) % 2;
        for (int k = 0; k < 8; k++)
        {
            double a = (k + beat * .5) * Math.PI / 4;
            f.Line(sx + (int)Math.Round(12 * Math.Cos(a)), sy + (int)Math.Round(12 * Math.Sin(a)),
                   sx + (int)Math.Round(15 * Math.Cos(a)), sy + (int)Math.Round(15 * Math.Sin(a)), Yellow);
        }

        f.Scroll(_clouds, (int)(t * 2));

        // globos que siempre están en el cielo
        for (int i = 0; i < 3; i++)
        {
            int span = W + 80;
            int x = Mod((int)(W * (.30 + i * .31)) - (int)(t * (1.2 + i * .3)) + 40, span) - 40;
            int y = (int)(H * (i == 1 ? .08 : .24 + i * .03)) + (int)Math.Round(3 * Math.Sin(t * .8 + i * 2));
            f.Draw(i == 1 ? _balloons[1] : _small[i], x, y);
        }

        f.Scroll(_far, (int)(t * 1.5));
        f.Scroll(_hills, (int)(t * 3.5));

        double ev = ((t - 20) % 32 + 32) % 32;
        if (ev < 16) FestivalBalloons(ev);

        int scroll = (int)(t * 6);
        f.Scroll(_town, scroll);
        foreach (var (mx, my, size, seed) in _mills)
        {
            int x = OnScreen(mx, scroll, _town.W);
            if (x > W + 30) continue;
            var sail = _sails[size][((int)(t * (size > 18 ? 4 : size > 12 ? 5 : 7)) + seed) % 4];
            f.Draw(sail, x - sail.W / 2, my - sail.H / 2);
        }
        foreach (var (cx, cy, seed) in _chimneys)
        {
            int x = OnScreen(cx, scroll, _town.W);
            if (x > W + 20) continue;
            for (int i = 0; i < 5; i++)
            {
                double p = (t * .4 + i / 5.0 + seed * .01) % 1;
                int px = x + (int)(p * p * 9), py = cy - (int)(p * 13);
                if (p < .7) f.Ellipse(px, py, p < .25 ? 1 : 2, 1, White);
                else f.Rect(px, py, 2, 1, CloudShade);
            }
        }

        River(t, scroll);
        Ducks(t);
        Boat(t);

        int near = (int)(t * 10);
        f.Scroll(_near, near);
        foreach (var (x0, y0, seed) in _flowers)
        {
            int x = OnScreen(x0, near, _near.W);
            if (x > W + 10) continue;
            int sway = (int)(t * 1.6 + seed * .37) % 2, high = 5 + seed % 5, top = y0 - high;
            f.Rect(x, top, 2, high, GrassDark);
            f.Line(x - 1, y0 - 4, x - 4, y0 - 7, GrassLight);
            f.Line(x + 2, y0 - 3, x + 5, y0 - 6, GrassDark);
            f.Sprite(x - 4 + sway, top - 6, Sunflower, "yod", FlowerColors);
            f.Px(x + sway, top - 3, Soil); f.Px(x + 2 + sway, top - 2, Soil);
        }
        foreach (var (x0, y0, seed) in _sheep)
        {
            int x = OnScreen(x0, near, _near.W);
            if (x > W + 10) continue;
            bool eating = (int)(t * .7 + seed * .13) % 3 == 0;
            f.Sprite(x, y0 - 11, Sheep[eating ? 1 : 0], "kws", SheepColors, seed % 2 == 0);
        }

        if (ev < 18) Kite(ev, t);   // hasta que sale el último moño de la cola
        f.Present(c, Palette, _scale);
    }

    private void River(double t, int scroll)
    {
        var f = _frame;
        int top = H - 27, frame = (int)(t * 2) % 2;
        // el agua queda detrás de la ribera y del puente: solo pinta donde la capa del pueblo está vacía
        for (int y = H - 37; y < H - 6; y++)
            for (int x = 0; x < W; x++)
                if (_town.Get(x + scroll, y) == 0) f.P[y * W + x] = y < top - 4 ? WaterDark : Water;
        for (int row = 0; row < 7; row++)
        {
            int y = H - 34 + row * 4;
            int flow = (int)(t * (6 + row)) ;
            for (int x = -Mod(flow + row * 13, 26); x < W; x += 26)
            {
                int bx = x + (row * 7 + frame * 2) % 9, len = 5 + (row + frame) % 3;
                for (int i = 0; i < len; i++)
                    if (_town.Get(bx + i + scroll, y) == 0 && bx + i >= 0 && bx + i < W)
                        f.Px(bx + i, y + (i == 0 || i == len - 1 ? frame : 0), y < H - 24 ? Water : WaterLight);
            }
        }
    }

    private static readonly string[] Duck =
    {
        "......kkk...",
        ".....kwwwk..",
        ".....kwkwoo.",
        "kk...kwwk...",
        "kwkkkwwwk...",
        ".kwwwswwwk..",
        "..kwsswwk...",
        "...kkkkk....",
    };

    /// <summary>Una pata y sus patitos remontando el río.</summary>
    private void Ducks(double t)
    {
        int lead = Mod((int)(W * .22) + (int)(3 * t), W + 140) - 30;
        for (int i = 0; i < 3; i++)
        {
            int x = lead - (i == 0 ? 0 : 6 + i * 11), y = H - 29 + (i == 0 ? 0 : 3) + ((int)(t * 2) + i) % 2;
            if (i == 0) _frame.Sprite(x, y, Duck, "kwos", DuckColors);
            else
            {
                _frame.Rect(x, y + 4, 6, 3, Ink); _frame.Rect(x + 1, y + 4, 4, 2, Yellow);
                _frame.Rect(x + 3, y + 1, 4, 4, Ink); _frame.Rect(x + 4, y + 2, 2, 2, Yellow); _frame.Px(x + 7, y + 3, Roof);
            }
            _frame.Rect(x - 3, y + 8 - (i == 0 ? 0 : 1), i == 0 ? 6 : 3, 1, WaterLight);
        }
    }

    private void Boat(double t)
    {
        var f = _frame;
        int x = (int)(W * .60 + 22 * Math.Sin(t * .12)), y = H - 17 + (int)(t * 2) % 2;
        // humo
        for (int i = 0; i < 5; i++)
        {
            double p = (t * .45 + i / 5.0) % 1;
            int rad = 1 + (int)(p * 3.4);
            int px = x + 27 - (int)(p * 34), py = y - 27 - (int)(p * 15);
            f.Ellipse(px, py, rad, rad, CloudShade);
            f.Ellipse(px - 1, py - 1, rad - 1, rad - 1, White);
        }
        // chimenea, cabina y casco
        f.Rect(x + 24, y - 25, 7, 12, Ink); f.Rect(x + 25, y - 24, 5, 11, Roof); f.Rect(x + 25, y - 22, 5, 2, Yellow);
        f.Rect(x + 8, y - 16, 30, 10, Ink); f.Rect(x + 9, y - 15, 28, 9, Wall); f.Rect(x + 6, y - 17, 34, 2, Ink);
        for (int i = 0; i < 4; i++) { f.Rect(x + 12 + i * 6, y - 13, 4, 4, Ink); f.Rect(x + 13 + i * 6, y - 12, 2, 2, Yellow); }
        f.Poly(Ink, x - 2, y - 7, x + 52, y - 7, x + 44, y + 3, x + 6, y + 3);
        f.Poly(White, x, y - 6, x + 49, y - 6, x + 47, y - 3, x + 2, y - 3);
        f.Poly(Roof, x + 2, y - 3, x + 47, y - 3, x + 43, y + 2, x + 6, y + 2);
        f.Rect(x + 6, y, 37, 2, RoofDark);
        // rueda de paletas a popa: dos cuadros
        int turn = (int)(t * 6) % 2;
        f.Ellipse(x - 2, y - 2, 7, 7, Ink);
        f.Ellipse(x - 2, y - 2, 5, 5, Soil);
        for (int k = 0; k < 4; k++)
        {
            double a = (k + turn * .5) * Math.PI / 4;
            int dx = (int)Math.Round(6 * Math.Cos(a)), dy = (int)Math.Round(6 * Math.Sin(a));
            f.Line(x - 2 - dx, y - 2 - dy, x - 2 + dx, y - 2 + dy, k % 2 == 0 ? Wall : WallShade);
        }
        f.Px(x - 2, y - 2, Ink);
        // estela y espuma
        f.Rect(x - 12, y + 3, 62, 2, WaterDark);
        for (int i = 0; i < 7; i++)
        {
            int px = x - 10 - i * 6 - turn * 3;
            f.Rect(px, y + 2 + (i + turn) % 2, 4 - i / 3, 1, i < 4 ? White : WaterLight);
        }
        f.Rect(x + 49, y + 1, 4, 1, White); f.Rect(x + 7, y + 3, 36, 1, WaterLight);
    }

    private void FestivalBalloons(double ev)
    {
        for (int i = 0; i < 5; i++)
        {
            double p = (ev - i * .7) / 12;
            if (p < 0) continue;
            int start = H - 40;
            int y = start - (int)(p * (start + 50));
            int x = (int)(W * (.34 + .13 * i) + Math.Sin(ev * .8 + i * 2) * 4 + p * (i - 2) * 16);
            var b = i % 2 == 0 ? _balloons[i] : _small[i];
            _frame.Draw(b, x, y);
        }
    }

    private void Kite(double ev, double t)
    {
        var f = _frame;
        (int X, int Y) At(double e) => ((int)(W + 14 - e * (W + 90) / 13), (int)(H * .47 + 9 * Math.Sin(e * 1.3) + 4 * Math.Sin(e * 3.1)));
        var (x, y) = At(ev);
        // cola: sigue el mismo camino, atrasada, con moños
        var prev = (X: x, Y: y + 11);
        for (int i = 1; i <= 16; i++)
        {
            var p = At(ev - i * .2);
            var cur = (p.X, Y: p.Y + 11 + (int)Math.Round(3 * Math.Sin(t * 7 - i * .9)) + i / 3);
            f.Line(prev.X, prev.Y, cur.X, cur.Y, Ink);
            if (i % 3 == 0)
            {
                byte col = i % 2 == 0 ? Yellow : Roof;
                f.Rect(cur.X - 2, cur.Y - 1, 2, 3, col); f.Rect(cur.X + 1, cur.Y - 1, 2, 3, col); f.Px(cur.X, cur.Y, Ink);
            }
            prev = cur;
        }
        f.Poly(Ink, x, y - 12, x + 10, y - 1, x, y + 13, x - 10, y - 1);
        f.Poly(Roof, x, y - 10, x + 8, y - 1, x, y + 11, x - 8, y - 1);
        f.Poly(Yellow, x, y - 10, x + 8, y - 1, x, y - 1);
        f.Poly(Yellow, x, y - 1, x, y + 11, x - 8, y - 1);
        f.Line(x, y - 10, x, y + 10, Ink);
        f.Line(x - 8, y - 1, x + 8, y - 1, Ink);
    }
}
