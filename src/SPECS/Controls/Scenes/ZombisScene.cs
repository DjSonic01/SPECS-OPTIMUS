using Specs.Core;
namespace Specs.Controls;

/// <summary>
/// «Última Noche»: una avenida en ruinas en píxel art, con niebla verde, luces anaranjadas y una multitud que camina.
/// Acá va lo que se arma una vez por tamaño; lo que se mueve está en ZombisScene.Movil.cs.
/// </summary>
internal sealed partial class ZombisScene : ILoadScene
{
    private static readonly PixelPaleta Pal = new();
    private static readonly byte Ink = Pal.Add("#06080d");
    private static readonly byte[]
        Fog = Pal.Add("#0c1c22", "#12292e", "#1a3b3d", "#265250", "#366c63", "#4e8a74", "#76a883"),
        Br = Pal.Add("#1a0c12", "#2f131d", "#4a1d27", "#6a2b2e", "#8a3f37", "#aa5842"),
        Bt = Pal.Add("#071318", "#0c1e24", "#122c32", "#1a3d41", "#265254"),
        Con = Pal.Add("#10141a", "#1b2228", "#2b3438", "#414b4a", "#5f6963", "#858c7e"),
        Ora = Pal.Add("#5e2812", "#a84a18", "#e87a26", "#ffb648", "#ffe7a6"),
        Gla = Pal.Add("#0a1a20", "#123039", "#1f4a52", "#3f7478"),
        Zg = Pal.Add("#1b281f", "#32462d", "#52703d", "#7a9552", "#a9bb74"),
        Zt = Pal.Add("#2a1a16", "#50301f", "#7d4d2c", "#ad7440", "#d39d5f"),
        Za = Pal.Add("#1d2026", "#353b40", "#555d5c", "#7d857b", "#a5aa96"),
        Zo = Pal.Add("#23221a", "#433f27", "#696238", "#918853", "#b9b07a");
    private static readonly byte[][] Clo =
    {
        Pal.Add("#140f1b", "#2a2133", "#46384f", "#65526b"), Pal.Add("#23110f", "#45211a", "#6f3a24", "#985a34"),
        Pal.Add("#0f1628", "#1b2a47", "#2e4468", "#4a668a"), Pal.Add("#2c0c12", "#5a171d", "#8c2a28", "#b84a38"),
        Pal.Add("#1a1d14", "#333824", "#525a38", "#76804f"), Pal.Add("#2b2721", "#4d463a", "#776d58", "#a59a7c"),
    };
    private static readonly byte[]
        CarPaint = Pal.Add("#1b1f1a", "#3a4334", "#66725a", "#98a37f", "#c9cfa6"),
        Pin = Pal.Add("#2f1420", "#6a2c40", "#b0566a", "#e59a98", "#ffd7c4"),
        Cre = Pal.Add("#2a2622", "#5a5247", "#94876f", "#cdbf9b", "#f3e8c6"),
        Neon = Pal.Add("#000001", "#000002", "#000003", "#000004"),
        Lit = Pal.Add("#000005", "#000006", "#000007");
    private static readonly byte Eye = Pal.Add("#ffcf4a");
    private static readonly byte[]
        Flr = Pal.Add("#ff5a3c", "#ffd2b0", "#ffffff"),
        Fir = Pal.Add("#c8371e", "#f27a22", "#ffc23e", "#fff3b0"),
        BtWall = { Bt[0], Bt[1], Bt[2], Bt[3], Bt[4], Bt[4] };

    private static readonly PixelColor[] Base = Pal.Colores();
    private static readonly bool[] Glow = Brillan();

    private static bool[] Brillan()
    {
        var g = new bool[256];
        foreach (byte[] ramp in new[] { Neon, Lit, Flr, Fir })
            foreach (byte i in ramp) g[i] = true;
        g[Eye] = g[Ora[3]] = g[Ora[4]] = true;
        return g;
    }

    private struct Walker { public int Kind, Y, Order; public double X, V, Phase; }

    private double _w, _h, _dpi;
    private int _scale, W, H, Gy, Vx;
    private PixelLienzo _bg = null!, _front = null!, _frame = null!;
    private PixelLuces _light = null!;
    private PixelColor[] _pal = null!;
    private (int X, int Y) _barrel;
    private readonly PixelLienzo[][] _kinds = new PixelLienzo[22][];
    private Walker[] _crowd = null!;
    private Crowd _inside = new(40);
    private readonly Fader _horde = new(23);
    private double _nextEntry;
    private readonly (int X, double Phase, int Size)[] _smoke = new (int, double, int)[26];
    private readonly (int X, int Y, int V, int I)[] _birds = new (int, int, int, int)[9], _papers = new (int, int, int, int)[7];
    private SceneLoad _load = SceneLoad.Empty;

    public void SetLoad(in SceneLoad load) => _load = load;

    public void Resize(double w, double h) { _w = w; _h = h; _dpi = 0; }

    public void Still(Lienzo c, double w, double h) { c.fillStyle = "#0c1c22"; c.fillRect(0, 0, w, h); }

    // ---------- piezas ----------

    private static int Floor(double v) => (int)Math.Floor(v);

    /// <summary>Muro de ladrillo con sombreado.</summary>
    private static void Brick(PixelLienzo q, int x, int y, int w, int h, byte[] c, ref PixelRng r)
    {
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                int o = (i + j / 3 % 2 * 4) % 8;
                q.Px(x + i, y + j, c[j % 3 == 2 || o == 7 ? 1 : 2]);
            }
        for (int n = 0; n < w * h / 60.0; n++)
        {
            int j = r.Next(0, Floor(h / 3.0)) * 3;
            int i = r.Next(0, Floor(w / 8.0)) * 8 - Floor(j / 3.0) % 2 * 4;
            byte col = c[r.Next(0, 5) < 3 ? 3 : 1];
            for (int a = 0; a < 7; a++)
                if (i + a >= 0 && i + a < w) { q.Px(x + i + a, y + j, col); q.Px(x + i + a, y + j + 1, col); }
        }
    }

    private static void Window(PixelLienzo q, int x, int y, int w, int h, byte[] c, int lit, ref PixelRng r)
    {
        q.Rect(x - 2, y - 3, w + 4, 3, c[4]);
        q.Rect(x - 2, y - 1, w + 4, 1, c[1]);
        q.Rect(x - 1, y, w + 2, h, c[0]);
        q.Rect(x - 2, y + h, w + 4, 2, c[4]);
        q.Rect(x - 2, y + h + 2, w + 4, 1, c[0]);
        if (lit == 0)
        {
            q.VRamp(x, y, w, h, Gla[2], Gla[1], Gla[0]);
            int k = r.Next(0, 4), half = Floor(h * .5);
            if (k == 0) { q.Rect(x, y, w, half, Clo[5][1]); q.Rect(x, y + half, w, 1, Clo[5][2]); }
            else if (k == 1) { q.Line(x + 1, y + 2, x + w - 3, y + h - 3, Gla[3]); q.Line(x + 3, y + 2, x + w - 2, y + h - 6, Gla[2]); }
            else if (k == 2) q.Poly(Ink, x + 2, y + 4, x + 7, y + 7, x + 5, y + 12, x + 8, y + 15, x + 1, y + 13);
        }
        else
        {
            q.Rect(x, y, w, h, Lit[lit - 1]);
            for (int j = 0; j < h; j += 2) q.Rect(x, y + j, w, 1, Ora[2]);
            if (r.Next(0, 2) != 0) { q.Rect(x, y, 2, h, Ora[0]); q.Rect(x + w - 2, y, 2, h, Ora[0]); }
        }
        q.Rect(x, y + h / 2 - 1, w, 1, c[0]);
        q.Rect(x, y + h / 2, w, 1, c[3]);
        q.Rect(x + w / 2, y, 1, h, c[0]);
    }

    private static void Building(PixelLienzo q, int x, int y, int w, int bot, byte[] c, ref PixelRng r, int lit, int cw, int fh)
    {
        Brick(q, x, y, w, bot - y, c, ref r);
        int n = Floor((w - 8) / (double)cw), m = Floor((w - n * cw) / 2.0);
        for (int fy = y + 18; fy + 22 < bot; fy += fh)
            for (int i = 0; i < n; i++)
            {
                int v = r.Next(0, 100);
                Window(q, x + m + i * cw + 6, fy, 11, 19, c, v < lit ? 1 + r.Next(0, 3) : 0, ref r);
                if (v > 88)
                {
                    int ax = x + m + i * cw + 5, ay = fy + 13;
                    q.Rect(ax, ay, 13, 8, Con[3]);
                    q.Rect(ax, ay, 13, 1, Con[4]);
                    for (int z = 0; z < 4; z++) q.Rect(ax + 2, ay + 2 + z, 6, 1, z % 2 != 0 ? Con[1] : Con[2]);
                }
            }
        q.Rect(x - 3, y - 8, w + 6, 8, c[3]);
        q.Rect(x - 4, y - 9, w + 8, 2, c[5]);
        q.Rect(x - 3, y - 1, w + 6, 1, c[0]);
        for (int i = 0; i < w + 4; i += 5) { q.Rect(x - 2 + i, y - 5, 3, 4, c[4]); q.Rect(x + i, y - 5, 1, 4, c[1]); }
        for (int i = 0; i < 7; i++)
        {
            int a = r.Next(0, w - 8), b = r.Next(10, bot - y - 12);
            int dw = r.Next(5, 14), dh = r.Next(6, 26);
            q.Down(x + a, y + b, dw, dh, c, .5);
        }
        q.Down(x, y, w, 10, c, .5);
        q.Rect(x, y, 1, bot - y, c[1]);
        q.Rect(x + w - 1, y, 1, bot - y, c[0]);
        q.Down(x + w - 7, y, 6, bot - y, c, .7);
    }

    private static void FireEscape(PixelLienzo q, int x, int y, int w, int floors, int fh)
    {
        for (int i = 0; i < floors; i++)
        {
            int b = y + i * fh;
            bool odd = i % 2 != 0;
            q.Rect(x, b, w, 2, Ink);
            q.Rect(x, b - 8, w, 1, Ink);
            for (int a = 0; a <= w; a += 3) q.Rect(x + a, b - 8, 1, 8, Ink);
            if (i < floors - 1)
                for (int z = 0; z < 2; z++)
                    q.Line(x + 4 + z * 3 + (odd ? w - 14 : 0), b, x + w - 10 + z * 3 - (odd ? w - 14 : 0), b + fh, Ink);
            for (int k = 2; k < fh; k += 4)
            {
                double f = k / (double)fh, a = odd ? Boceto.Lerp(w - 10, 4, f) : Boceto.Lerp(4, w - 10, f);
                q.Rect(x + Floor(a), b + k, 4, 1, Con[1]);
            }
            q.Line(x, b + 2, x + 5, b + 8, Ink);
            q.Line(x + w, b + 2, x + w - 5, b + 8, Ink);
        }
    }

    /// <summary>Frente de local.</summary>
    private static void Shop(PixelLienzo q, int x, int y, int w, int h, ref PixelRng r, byte[] c, string name, byte ink, int door,
        bool lit, bool boards = false, byte[]? awning = null)
    {
        q.Rect(x, y, w, h, Con[0]);
        q.Rect(x, y, w, 10, c[1]);
        q.Rect(x, y, w, 1, c[3]);
        q.Rect(x, y + 9, w, 1, c[0]);
        if (name.Length > 0) q.Text(x + 40, y + 3, name, ink);
        for (int i = 4; i < w - 8;)
        {
            bool isDoor = Math.Abs(i - door) < 10;
            int ww = isDoor ? 14 : Math.Min(26, w - 6 - i);
            if (ww < 6) break;
            if (isDoor)
            {
                q.Rect(x + i, y + 13, ww, h - 13, c[0]);
                q.Rect(x + i + 2, y + 15, ww - 4, h - 18, lit ? Lit[1] : Gla[0]);
                q.Rect(x + i + 2, y + 15 + Floor(h * .4), ww - 4, 2, c[1]);
                q.Px(x + i + ww - 4, y + 15 + Floor(h * .45), Ora[3]);
            }
            else
            {
                q.Rect(x + i, y + 13, ww, h - 20, lit ? Lit[0] : Gla[1]);
                if (lit)
                    for (int j = 0; j < h - 20; j += 3) q.Rect(x + i, y + 13 + j, ww, 1, Ora[2]);
                else
                {
                    q.VRamp(x + i, y + 13, ww, h - 20, Gla[2], Gla[1], Gla[0]);
                    q.Line(x + i + 3, y + 15, x + i + ww - 5, y + h - 10, Gla[3]);
                }
                if (boards)
                    for (int b = 0; b < 4; b++)
                    {
                        int by = y + 14 + b * Floor((h - 22) / 4.0) + r.Next(-1, 2), t = r.Next(-2, 3);
                        q.Poly(Zt[1 + b % 2], x + i - 2, by, x + i + ww + 2, by + t, x + i + ww + 2, by + t + 4, x + i - 2, by + 4);
                        q.Line(x + i - 2, by, x + i + ww + 1, by + t, Zt[3]);
                        q.Px(x + i, by + 2, Ink);
                        q.Px(x + i + ww - 1, by + t + 2, Ink);
                    }
                q.Rect(x + i - 1, y + h - 7, ww + 2, 7, c[1]);
                q.Rect(x + i - 1, y + h - 7, ww + 2, 1, c[3]);
            }
            i += ww + 4;
        }
        if (awning is not null)
            for (int i = 0; i < w; i++)
            {
                byte col = i / 6 % 2 != 0 ? awning[3] : awning[1];
                int b = 7 + (i % 6 == 0 || i % 6 == 5 ? 0 : 1);
                for (int j = 0; j < b; j++) q.Px(x + i, y + 10 + j, j == b - 1 ? awning[0] : col);
            }
    }

    private static void LampPost(PixelLienzo q, int x, int y, int h, int dir)
    {
        q.Rect(x - 1, y - h, 2, h, Ink);
        q.Rect(x, y - h, 1, h, Con[2]);
        q.Rect(x - 3, y - 5, 6, 5, Con[1]);
        q.Rect(x - 3, y - 5, 6, 1, Con[3]);
        for (int i = 0; i < 20; i++)
        {
            double a = i / 20.0 * Math.PI / 2;
            q.Px(x + dir * Floor(Math.Sin(a) * 18), y - h - Floor(Math.Sin(a * 2) * 5), Con[2]);
        }
        q.Rect(x + dir * 18 - 4, y - h, 9, 3, Con[1]);
        q.Rect(x + dir * 18 - 3, y - h + 3, 7, 1, Ora[4]);
    }

    /// <summary>Auto de costado, 70 de largo.</summary>
    private static void Car(PixelLienzo q, int x, int y, byte[] c, bool broken)
    {
        q.Shade(x + 3, y - 2, 66, 4, Ink, .8);
        q.Poly(c[2], x + 1, y - 9, x + 3, y - 14, x + 18, y - 16, x + 26, y - 25, x + 48, y - 25, x + 56, y - 16, x + 67, y - 14, x + 70, y - 8, x + 69, y - 4, x + 2, y - 4);
        q.Poly(c[3], x + 3, y - 14, x + 18, y - 16, x + 56, y - 16, x + 67, y - 14, x + 67, y - 12, x + 3, y - 12);
        q.Rect(x + 27, y - 26, 21, 2, c[3]);
        q.Rect(x + 2, y - 7, 67, 1, c[1]);
        q.Rect(x + 2, y - 5, 67, 2, c[0]);
        q.Poly(Gla[1], x + 21, y - 16, x + 27, y - 23, x + 36, y - 23, x + 36, y - 16);
        q.Poly(Gla[1], x + 38, y - 16, x + 38, y - 23, x + 47, y - 23, x + 53, y - 16);
        q.Line(x + 24, y - 17, x + 30, y - 23, Gla[3]);
        q.Line(x + 40, y - 17, x + 44, y - 23, Gla[2]);
        if (broken) q.Poly(Ink, x + 40, y - 21, x + 47, y - 22, x + 49, y - 17, x + 43, y - 16);
        q.Rect(x + 37, y - 15, 1, 10, c[1]);
        q.Rect(x + 20, y - 15, 1, 9, c[1]);
        q.Rect(x + 40, y - 13, 4, 1, c[4]);
        q.Rect(x + 67, y - 12, 3, 3, Ora[1]);
        q.Rect(x + 1, y - 12, 3, 3, Cre[3]);
        for (int a = 15; a <= 55; a += 40)
        {
            q.Ellipse(x + a, y - 5, 6, 6, Ink);
            q.Ellipse(x + a, y - 5, 4, 4, Con[1]);
            q.Ellipse(x + a, y - 5, 2, 2, Con[4]);
        }
        q.Shade(x + 8, y - 12, 7, 3, Zt[1], .5);
        q.Shade(x + 58, y - 11, 6, 4, Zt[1], .5);
        q.Shade(x + 28, y - 9, 8, 2, Zt[1], .5);
    }

    /// <summary>Camioncito de helados.</summary>
    private static void Truck(PixelLienzo q, int x, int y)
    {
        q.Shade(x + 2, y - 2, 82, 4, Ink, .8);
        q.Rect(x, y - 44, 62, 40, Cre[3]);
        q.Rect(x, y - 44, 62, 2, Cre[4]);
        q.Rect(x, y - 18, 62, 13, Pin[2]);
        q.Rect(x, y - 18, 62, 1, Pin[4]);
        q.Rect(x, y - 6, 84, 3, Cre[1]);
        q.Poly(Cre[3], x + 62, y - 36, x + 72, y - 36, x + 79, y - 20, x + 84, y - 18, x + 84, y - 5, x + 62, y - 5);
        q.Poly(Gla[2], x + 65, y - 33, x + 71, y - 33, x + 76, y - 20, x + 65, y - 20);
        q.Line(x + 67, y - 21, x + 71, y - 32, Gla[3]);
        q.Rect(x + 62, y - 18, 22, 12, Pin[2]);
        q.Rect(x + 81, y - 15, 3, 4, Ora[3]);
        q.Rect(x + 9, y - 37, 36, 17, Ink);
        q.Rect(x + 10, y - 36, 34, 15, Lit[2]);
        for (int j = 0; j < 15; j += 3) q.Rect(x + 10, y - 36 + j, 34, 1, Ora[2]);
        q.Rect(x + 7, y - 21, 40, 2, Cre[4]);
        for (int i = 0; i < 40; i++)
            for (int j = 0; j < 6; j++)
                if (j < 5 || i % 5 < 3) q.Px(x + 7 + i, y - 42 + j, i / 5 % 2 != 0 ? Pin[1] : Cre[4]);
        q.Text(x + 8, y - 14, "HELADOS", Cre[4]);
        q.Poly(Zt[3], x + 46, y - 50, x + 58, y - 50, x + 52, y - 42);
        q.Poly(Zt[2], x + 50, y - 50, x + 58, y - 50, x + 52, y - 42);
        for (int i = 0; i < 3; i++) q.Ball(x + 52, y - 53 - i * 5, 7 - i * 2, 4, Pin.AsSpan(1, 4));
        q.Ball(x + 52, y - 67, 2, 2, Clo[3]);
        for (int a = 15; a <= 68; a += 53)
        {
            q.Ellipse(x + a, y - 4, 7, 7, Ink);
            q.Ellipse(x + a, y - 4, 4, 4, Con[2]);
            q.Ellipse(x + a, y - 4, 2, 2, Con[4]);
        }
        ReadOnlySpan<int> rust = stackalloc int[] { 4, 30, 5, 18, 48, 34, 10, 9, 20, 12, 16, 5, 64, 14, 8, 6, 2, 42, 14, 3 };
        for (int k = 0; k < rust.Length; k += 4) q.Shade(x + rust[k], y - rust[k + 1], rust[k + 2], rust[k + 3], Zt[1], .45);
    }

    private static PixelLienzo[] WalkerFrames(int k)
    {
        var r = new PixelRng((uint)(k * 97 + 5));
        bool big = k % 7 == 3;
        int hat = new[] { 0, 1, 5, 0, 3, 2, 4, 0 }[k % 8];
        byte[] sh = Clo[r.Next(0, 6)];
        byte[] pa = Clo[new[] { 2, 0, 1, 5 }[r.Next(0, 4)]];
        int hh = big ? 36 : r.Next(30, 35);
        int lean = big ? 1 : r.Next(1, 4);
        var o = new PersonaRasgos
        {
            Ink = Ink, Eye = Eye, Sk = (k % 4) switch { 0 or 2 => Zg, 1 => Za, _ => Zo }, Sh = sh, Pa = pa, Big = big,
            Dress = k % 5 == 2 && k % 2 != 0 ? 11 : 0, Hh = hh, Lean = lean, Arm = k % 3, Torn = true, Hat = hat,
            Hc = hat == 5 ? Clo[3] : hat == 3 ? new[] { Ora[1], Ora[2], Ora[3] } : hat == 4 ? Clo[2] : Clo[k % 2],
            Seed = k * 13 + 3,
        };
        var frames = new PixelLienzo[5];
        for (int f = 0; f < 5; f++) frames[f] = Persona.Dibujar(o, f);
        return frames;
    }

    // ---------- la avenida ----------

    private void Build(double dpi)
    {
        _dpi = dpi;
        _scale = Math.Max(2, (int)Math.Floor(_h * dpi / 256 + .5));
        W = (int)Math.Ceiling(_w * dpi / _scale);
        H = (int)Math.Ceiling(_h * dpi / _scale);
        Gy = H - 36;
        var q = _bg = new PixelLienzo(W, H);
        _front = new PixelLienzo(W, H);
        _frame = new PixelLienzo(W, H);
        _light = new PixelLuces(W, H);
        _pal = (PixelColor[])Base.Clone();
        var r = new PixelRng(41);
        int xl = Math.Max(96, Floor(W * .335)), xr = W - Math.Max(70, Floor(W * .27));
        Vx = Floor((xl + xr) / 2.0) + 6;
        int hz = Gy - 26, vx = Vx;
        q.VRamp(0, 0, W, hz, Fog[0], Fog[1], Fog[2], Fog[3], Fog[4], Fog[5]);
        q.Rect(0, hz, W, H - hz, Fog[4]);

        // ciudad lejana en tres planos de niebla
        ReadOnlySpan<int> planes = stackalloc int[] { 0, 4, 44, 16, 30, 1, 3, 74, 14, 26, 2, 2, 106, 12, 24 };
        for (int p = 0; p < planes.Length; p += 5)
        {
            int z = planes[p], c = planes[p + 1], top = planes[p + 2], wmin = planes[p + 3], wmax = planes[p + 4];
            for (int x = xl - 30; x < xr + 30;)
            {
                int bw = r.Next(wmin, wmax), t = top + r.Next(-20, 26);
                q.Rect(x, t, bw, hz - t, Fog[c]);
                if (r.Next(0, 3) == 0) { q.Rect(x + 4, t - 7, bw - 8, 7, Fog[c]); q.Rect(x + bw / 2, t - 18, 1, 12, Fog[c]); }
                if (r.Next(0, 4) == 0)
                {
                    q.Rect(x + 5, t - 8, 7, 6, Fog[c]);
                    q.Poly(Fog[c], x + 4, t - 8, x + 13, t - 8, x + 8, t - 12);
                    q.Line(x + 5, t - 2, x + 5, t, Fog[c]);
                    q.Line(x + 11, t - 2, x + 11, t, Fog[c]);
                }
                if (z != 0)
                    for (int j = t + 5; j < hz - 6; j += 6)
                        for (int i = 3; i < bw - 3; i += 4)
                        {
                            int v = r.Next(0, 40);
                            if (v < 3) q.Rect(x + i, j, 2, 3, v != 0 ? Ora[1] : Lit[0]);
                            else if (v < 22) q.Rect(x + i, j, 2, 3, Fog[c - 1]);
                        }
                for (int j = 0; j < 40; j++) q.Shade(x, hz - 1 - j, bw, 1, Fog[Math.Min(5, c + 1)], .75 * (1 - j / 40.0));
                x += bw + r.Next(-2, 3);
            }
        }

        // viaducto con un tren detenido
        int by = Gy - 92;
        q.Rect(xl - 4, by, xr - xl + 8, 7, Bt[1]);
        q.Rect(xl - 4, by, xr - xl + 8, 1, Bt[3]);
        for (int x = xl - 4; x < xr + 4; x += 12) { q.Line(x, by + 7, x + 6, by + 13, Bt[1]); q.Line(x + 6, by + 13, x + 12, by + 7, Bt[1]); }
        q.Rect(xl - 4, by + 13, xr - xl + 8, 2, Bt[1]);
        for (int k = 0; k < 2; k++)
        {
            int x = k == 0 ? xl + 22 : xr - 26;
            q.Rect(x, by + 15, 5, Gy - by - 30, Bt[1]);
            q.Rect(x, by + 15, 1, Gy - by - 30, Bt[3]);
            q.Rect(x - 3, by + 15, 11, 3, Bt[1]);
        }
        for (int i = 0; i < 2; i++)
        {
            int x = vx - 46 + i * 50;
            q.Rect(x, by - 21, 47, 20, Con[1]);
            q.Rect(x, by - 21, 47, 1, Con[3]);
            q.Rect(x, by - 6, 47, 2, Br[3]);
            for (int a = 0; a < 5; a++) q.Rect(x + 3 + a * 9, by - 17, 6, 8, a == 2 ? Ink : (a + i) % 3 != 0 ? Gla[1] : Lit[2]);
            q.Ellipse(x + 7, by - 1, 2, 2, Ink);
            q.Ellipse(x + 38, by - 1, 2, 2, Ink);
            q.Shade(x, by - 21, 47, 20, Fog[2], .22);
        }

        // fachadas que se alejan por la avenida
        for (int i = 4; i >= 0; i--)
        {
            byte c = i switch { 0 => Bt[2], 1 => Bt[3], 2 => Fog[2], 3 => Fog[3], _ => Fog[4] };
            byte d = i switch { 0 => Bt[1], 1 => Bt[2], 2 => Fog[1], 3 => Fog[2], _ => Fog[3] };
            int lx = xl + 6 + i * 11, rx = xr - 6 - i * 11, t = 100 + i * 11, g = hz + 14 - i * 4;
            for (int side = 0; side < 2; side++)
            {
                int x = side == 0 ? lx : rx - 14;
                q.Rect(x, t + r.Next(-9, 9), 15, g - t + 10, c);
                for (int j = t + 14; j < g - 8; j += 9)
                    for (int a = 2; a < 12; a += 5)
                    {
                        int v = r.Next(0, 12);
                        q.Rect(x + a, j, 3, 5, v == 0 ? Lit[1] : v < 2 ? Ora[1] : d);
                    }
                q.Rect(side == 0 ? x + 14 : x, t + 10, 1, g - t - 4, d);
            }
        }

        // calzada mojada
        for (int y = hz + 2; y < H; y++)
        {
            double k = (y - hz) / (double)(H - hz);
            for (int x = 0; x < W; x++)
            {
                double n = Math.Sin(x * .19 + y * 2.3) + Math.Sin(x * .047 - y);
                q.Px(x, y, k < .3 ? (PixelLienzo.Dither(x, y, 1 - k * 3) ? Fog[4] : Fog[3])
                    : k < .5 ? (PixelLienzo.Dither(x, y, (.5 - k) * 5) ? Fog[3] : Con[2])
                    : PixelLienzo.Dither(x, y, .18 + n * .12) ? Con[2] : Con[1]);
            }
        }
        q.VRamp(vx - 22, hz + 1, 44, 12, Fog[5], Fog[4], Fog[4]);
        for (int i = 0; i < 12; i++)
        {
            double k = i / 12.0;
            int y = Floor(hz + 4 + k * k * 60);
            if (y < Gy - 2) q.Rect(Floor(vx - 1 - k * 2), y, 2 + Floor(k * 3), 1 + Floor(k * 3), Fog[5]);
        }
        for (int i = 0; i < 9; i++)
        {
            int y = hz + 5 + r.Next(0, 9), x = vx + r.Next(-40, 40);
            q.Rect(x, y, 6, 4, Fog[2]);
            q.Rect(x + 1, y - 2, 4, 2, Fog[2]);
            q.Px(x, y + 1, i % 3 != 0 ? Fog[5] : Ora[2]);
        }

        // edificios grandes de los costados
        Building(q, -6, 26, xl + 4, Gy, Br, ref r, 12, 24, 36);
        Building(q, xr, 14, W - xr + 6, Gy, BtWall, ref r, 16, 23, 35);
        FireEscape(q, xl - 50, 72, 42, 3, 36);
        q.Rect(xl - 5, 30, 2, Gy - 70, Ink);
        q.Rect(xl - 4, 30, 1, Gy - 70, Br[4]);
        Shop(q, -6, Gy - 50, xl + 4, 50, ref r, Clo[4], "", Cre[3], xl - 34, lit: true, boards: true);
        q.Text(xl - 60, Gy - 47, "MERCADO", Cre[3]);
        Shop(q, xr, Gy - 50, W - xr + 6, 50, ref r, Clo[1], "RADIO", Ora[3], 40, lit: false, awning: Clo[3]);

        // carteles: hotel vertical y bar
        int hx = xr - 13;
        q.Rect(hx - 1, 62, 13, 52, Ink);
        q.Rect(hx, 63, 11, 50, Bt[0]);
        q.Text(hx + 3, 66, "HOTEL", Neon[0], down: true);
        for (int i = 0; i < 50; i += 3) { q.Px(hx, 63 + i, Neon[1]); q.Px(hx + 10, 63 + i, Neon[1]); }
        q.Rect(hx + 11, 70, 4, 1, Ink);
        q.Rect(hx + 11, 104, 4, 1, Ink);
        q.Rect(xl - 3, Gy - 74, 27, 13, Ink);
        q.Rect(xl - 2, Gy - 73, 25, 11, Br[0]);
        q.Text(xl + 2, Gy - 70, "BAR", Neon[2]);
        q.Rect(xl - 2, Gy - 73, 25, 1, Neon[3]);
        q.Rect(xl - 2, Gy - 63, 25, 1, Neon[3]);

        // cables y zapatillas colgadas
        ReadOnlySpan<int> wires = stackalloc int[] { xl, 58, xr, 70, 16, xl, 64, xr, 52, 22, xl, 96, xr, 88, 10 };
        for (int i = 0; i < wires.Length; i += 5)
        {
            int x0 = wires[i], y0 = wires[i + 1], x1 = wires[i + 2], y1 = wires[i + 3], sag = wires[i + 4];
            for (int x = x0; x < x1; x++)
            {
                double k = (x - x0) / (double)(x1 - x0);
                q.Px(x, Floor(Boceto.Lerp(y0, y1, k) + Math.Sin(k * Math.PI) * sag), Ink);
            }
        }
        q.Line(vx + 8, 82, vx + 6, 88, Ink);
        q.Line(vx + 8, 82, vx + 11, 89, Ink);
        q.Rect(vx + 3, 88, 5, 2, Cre[2]);
        q.Rect(vx + 10, 89, 5, 2, Cre[2]);

        // vereda y cordón
        q.Rect(0, Gy, W, 7, Con[3]);
        q.Rect(0, Gy, W, 1, Con[5]);
        for (int x = r.Next(0, 20); x < W; x += 21) q.Rect(x, Gy + 1, 1, 6, Con[1]);
        q.Rect(0, Gy + 7, W, 3, Con[1]);
        q.Rect(0, Gy + 7, W, 1, Con[4]);
        q.Rect(0, Gy + 10, W, 2, Ink);
        q.Down(0, Gy + 1, W, 6, Con, .3);
        for (int x = 14; x < W; x += 46) { q.Rect(x, H - 9, 24, 2, Cre[1]); q.Shade(x, H - 9, 24, 2, Con[1], .4); }
        ReadOnlySpan<int> lamps = stackalloc int[] { xl + 52, xr - 34 };
        LampPost(q, xl + 34, Gy + 2, 98, 1);
        LampPost(q, xr - 16, Gy + 2, 104, -1);
        _barrel = (xl + 80, Gy + 3);

        var light = _light;
        for (int i = 0; i < lamps.Length; i++)
        {
            int x = lamps[i];
            light.Spot(x, Gy - 96, 34, 30, i, 1);
            for (int y = Gy - 100; y < Gy + 8; y++)
            {
                double k = (y - Gy + 100) / 108.0, ww = 6 + k * 44;
                for (double a = -ww; a <= ww; a++) light.Put(Floor(x + a), y, i, (1 - Math.Abs(a) / ww) * (.75 - k * .2));
            }
            light.Spot(x, Gy + 8, 66, 20, i, 1);
        }
        light.Spot(hx + 5, 88, 34, 46, 2, .8);
        light.Spot(xl + 10, Gy - 66, 36, 32, 2, .8);
        light.Spot(xr + 20, Gy + 12, 50, 14, 2, .5);
        light.Spot(_barrel.X, _barrel.Y - 12, 40, 34, 4, 1);
        light.Spot(_barrel.X, _barrel.Y + 8, 56, 14, 4, 1);
        light.Spot(xl - 40, Gy + 4, 58, 26, 5, .8);
        light.Spot(Floor(W * .72), Gy - 8, 34, 26, 5, .8);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                if (light.M[y * W + x] != 0) continue;
                double dx = (x - vx) / (W * .75), dy = (y - 60) / (H * 1.05), f = 1 - Math.Sqrt(dx * dx + dy * dy);
                if (f > 0) light.Put(x, y, 3, f * 1.1);
            }

        // autos y escombros
        Truck(q, Floor(W * .66), Gy + 9);
        Car(q, xl - 58, Gy + 10, CarPaint, true);
        for (int i = 0; i < 70; i++)
        {
            int x = r.Next(0, W), y = r.Next(Gy + 2, H - 1);
            byte col = r.Next(0, 5) switch { 0 => Con[4], 1 => Con[0], 2 => Br[3], 3 => Cre[1], _ => Zt[2] };
            int rw = r.Next(1, 4), rh = 1 + r.Next(0, 2);
            q.Rect(x, y, rw, rh, col);
        }
        for (int y = Gy + 13; y < H; y++)
            foreach (int x in lamps)
                for (int a = -13; a <= 13; a++)
                    if (PixelLienzo.Dither(x + a, y, .5 - Math.Abs(a) / 30.0 + Math.Sin(y * 1.7) * .15)) q.Px(x + a, y, a % 3 != 0 ? Ora[0] : Ora[1]);

        // primer plano: capó, valla y un hidrante
        var front = _front;
        front.Rect(0, H - 4, W, 4, Ink);
        for (int i = 0; i < 40; i++)
        {
            int x = r.Next(0, W);
            int x0 = x - r.Next(2, 6), y1 = H - 4 - r.Next(2, 8), x2 = x + r.Next(2, 6);
            front.Poly(Ink, x0, H - 3, x, y1, x2, H - 3);
        }
        int zx = W - 66;
        for (int y = H - 22; y <= H - 13; y += 9)
        {
            front.Rect(zx, y, 44, 5, Cre[3]);
            for (int i = 0; i < 44; i++)
                for (int j = 0; j < 5; j++)
                    if ((i + j) % 12 < 6) front.Px(zx + i, y + j, Ora[2]);
            front.Rect(zx, y + 4, 44, 1, Ink);
        }
        front.Rect(zx + 4, H - 25, 3, 24, Con[3]);
        front.Rect(zx + 37, H - 25, 3, 24, Con[3]);
        front.Ellipse(zx + 5, H - 27, 2, 2, Ora[3]);
        front.Ellipse(zx + 38, H - 27, 2, 2, Ora[3]);

        for (int k = 0; k < _kinds.Length; k++) _kinds[k] = WalkerFrames(k);
        var crowd = new Walker[40];
        _inside = new Crowd(crowd.Length);
        _nextEntry = 0;
        for (int i = 0; i < crowd.Length; i++)
        {
            int x = r.Next(0, W + 60);
            double speed = r.Next(30, 80) / 10.0;
            speed *= r.Next(0, 5) == 0 ? -1 : 1;
            int y = Gy + 3 + (i % 3 == 0 ? r.Next(16, 26) : i % 3 == 1 ? r.Next(8, 15) : r.Next(1, 7));
            double phase = r.Next(0, 40) / 10.0;
            r.Next(0, 1000);   // lo gasta el boceto: sin esto cambiaría todo lo que sigue
            crowd[i] = new Walker { Kind = i * 7 % 22, X = x, V = speed, Y = y, Phase = phase, Order = i };
        }
        _crowd = crowd.OrderBy(z => z.Y).ToArray();   // de atrás hacia adelante, sin alterar los empates
        for (int i = 0; i < _smoke.Length; i++)
        {
            int x = r.Next(-30, 30);
            double phase = r.Next(0, 100) / 100.0;
            _smoke[i] = (x, phase, r.Next(3, 9));
        }
        for (int i = 0; i < _birds.Length; i++) { int x = r.Next(0, W), y = r.Next(28, 70), v = r.Next(8, 16); _birds[i] = (x, y, v, r.Next(0, 9)); }
        for (int i = 0; i < _papers.Length; i++) { int x = r.Next(0, W), y = r.Next(0, 30), v = r.Next(14, 30); _papers[i] = (x, y, v, r.Next(0, 7)); }
    }
}
