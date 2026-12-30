using System.Windows.Media;
using Specs.Core;

namespace Specs.Controls;

/// <summary>
/// «Crónicas 16-Bit»: combate por turnos en la sala de una torre. Grupo y coloso propios; la ficha del grupo
/// son los datos de la PC. Acá va lo que se arma una vez por tamaño; lo que se mueve está en RpgScene.Movil.cs.
/// </summary>
internal sealed partial class RpgScene : ILoadScene
{
    // ---------- paleta (rampas de oscuro a claro) ----------
    private static readonly PixelPaleta Pal = new();
    private static readonly byte[]
        Wall = Pal.Add("#171a2e", "#23283f", "#323a52", "#454f66", "#5d6a7e", "#7d8b98"),
        Flo = Pal.Add("#2c2433", "#4a3c42", "#6d5a50", "#8f7a60", "#ad9872", "#c9b78c"),
        Gold = Pal.Add("#4a2c18", "#7d4d1e", "#b87e2b", "#e8b545", "#ffe58a"),
        Sto = Pal.Add("#1c1b2c", "#33344a", "#50556a", "#737c8c", "#9ba6ae", "#c9d2d0"),
        Red = Pal.Add("#3a0f24", "#6e1730", "#a82a38", "#d8503f"),
        Tea = Pal.Add("#0f2c3c", "#1a5560", "#2a8a86", "#5cc4ae"),
        Mos = Pal.Add("#22382b", "#3d5c33", "#63833c"),
        Sky = Pal.Add("#000001", "#000002", "#000003", "#000004", "#000005", "#000006", "#000007", "#000008"),
        Star = Pal.Add("#fffdf0", "#fffdf1"),
        Fla = Pal.Add("#c8371e", "#f27a22", "#ffc23e", "#fff3b0"),
        Heart = Pal.Add("#0a0a10", "#101018", "#181820");
    private static readonly byte Ink = Pal.Add("#140f22"), Sh = Pal.Add("#1d1826"), White = Pal.Add("#ffffff");
    private static readonly byte[] Fx = Pal.Add("#7bd8ff", "#c79bff", "#ffe36e", "#8affb0");

    private const string Keys = "ksSoOhtTgGmMwpPbBcfFry";
    private static readonly byte[] KeyColors = Pal.Add(
        "#1a1226", "#f6cda6", "#c98f74", "#ec7a2c", "#a8431d", "#ffb25a", "#36b3a4", "#1c6e74", "#ffd257", "#b57a25", "#d3dbe6",
        "#8391a8", "#ffffff", "#8b5bd6", "#53318f", "#7a4a2c", "#4e2c1e", "#6ff2ee", "#f08a34", "#fff0d2", "#d9463f", "#ffe36e");

    private static readonly PixelColor[] Base = Pal.Colores();
    private static readonly bool[] Glow = Brillan();

    private static bool[] Brillan()
    {
        var g = new bool[256];
        foreach (byte[] ramp in new[] { Sky, Star, Fla, Heart, Fx })
            foreach (byte i in ramp) g[i] = true;
        g[White] = true;
        return g;
    }

    private static readonly string[][] Hero =
    {
        new[]
        {
            "......kkkkk.....", "....kkhhoookk...", "...khhoooooook..", "..khoooooooooOk.", "..koooooooooOOk.", ".koooooooooooOOk",
            ".koosoosooooOOkk", ".kosssssoosOOkok", ".kskssksssOOkoOk", ".kskssksssSkoOk.", "..ksssssssSkkk..", "...kkSSSSkk.....",
            "...kggmmggkk....", "..kttmmmmttTk...", ".ksktmggmtTksk..", ".ksktmmmmtTkSk..", ".kmkgggggggkmk..", "..kkttttttTkk...",
            "...kttTttTTk....", "...kttk.kTTk....", "...kbbk.kBBk....", "..kbbbk.kBBBk...", "..kbbbk.kBBBk...", "..kkkkk.kkkkk...",
        },
        new[]
        {
            "......kkkkk.....", "....kkppppPkk...", "...kppppppppPk..", "..kpppPPPPpppPk.", "..kppPwwwwPppPk.", ".kppPwwwwwwPpPPk",
            ".kpPwswwswwwPPPk", ".kpPssssssswPPPk", ".kpPskssksssPPPk", ".kkPskssksssPPk.", "...ksssssssPPk..", "...kkSSSSSkPPk..",
            "..kkgppgppPkk...", ".kwkpppgpppPPk..", ".kwwkppgppPkwwk.", ".kskkppgppPkkwk.", "..kkpppgpppPkk..", "..kppppgppppPk..",
            "..kpppwgwpppPk..", ".kppppwgwpppPPk.", ".kpppwwgwwppPPk.", ".kwwwwwgwwwwwwk.", ".kkbbkkkkkbbkkk.", "...kkk...kkkk...",
        },
        new[]
        {
            ".......kk.......", "......krrk......", ".......kk.......", "...kkkkkkkkk....", "..kmmmmmmmMMk...", ".kmmwmmmmmmMMk..",
            ".kmkkkkkkkmMMkk.", ".kkcwkkcwkkMMkGk", ".kkcckkcckkMMkGk", ".kmkkkkkkkmMMkk.", ".kmmmkkkmmmMMk..", "..kMMMMMMMMMk...",
            "...kkkgggkkk....", ".kkgggggggGGkk..", "kmkgkkkkkgGGkMk.", "kmkgkyyykgGGkMk.", "kMkgkyrykgGGkMk.", "kMkgkkkkkgGGkMk.",
            ".kkkgggggGGkkk..", "...kkkkkkkkk....", "...kmk...kMk....", "..kmmk...kMMk...", ".kmmmk...kMMMk..", ".kkkkk...kkkkk..",
        },
        new[]
        {
            "", "", "", "", "", "", ".k...k..........", "kfk.kfk.....kkk.", "kFfkfFk....kfffk", "kffffffk..kffffk", "kffffffk..kfffFk",
            "kfkffkffk.kffFFk", "kfkffkffk.kffFk.", "kFFffffFk.kffk..", ".kFFFFFFkkkffk..", "..kkrrrrrkfffk..", "..krrrrrrrffk...",
            "..kffFFfffffk...", "..kffFFFfffffk..", "..kffFFffffffk..", "..kfkffkkfkffk..", "..kfkffk.kfkfk..", "..kkkkkk.kkkkk..", "",
        },
    };

    // ---------- estado por tamaño ----------
    private double _w, _h, _dpi;
    private int _scale, W, H, Hz, Cx;
    private PixelLienzo _bg = null!, _frame = null!;
    private PixelLuces _light = null!;
    private readonly List<(int X, int Y, int I)> _flames = new();
    private readonly PixelLienzo[] _boss = new PixelLienzo[3];
    private int _bossX, _bossY, _partyX, _partyY;
    private SceneLoad _load = SceneLoad.Empty;
    private Layer _hud = null!, _banner = null!;
    private (double, double?, double?, double?)? _painted;   // usos con los que se pintó la ventana
    private string _font8 = "", _font9 = "", _font11 = "";
    private string[] _names = null!, _moves = null!, _bosses = null!;
    private string _down = "", _slam = "", _allOut = "", _victory = "", _noData = "";

    public void SetLoad(in SceneLoad load) => _load = load;

    public void Resize(double w, double h) { _w = w; _h = h; _dpi = 0; }

    public void Still(Lienzo c, double w, double h) { c.fillStyle = "#171a2e"; c.fillRect(0, 0, w, h); }

    private void Build(double dpi)
    {
        _dpi = dpi;
        _scale = Math.Max(2, (int)Math.Floor(_h * dpi / 256 + .5));
        W = (int)Math.Ceiling(_w * dpi / _scale);
        H = (int)Math.Ceiling(_h * dpi / _scale);
        Hz = (int)Math.Floor(H * .445 + .5);
        Cx = W / 2;
        _bg = new PixelLienzo(W, H);
        _frame = new PixelLienzo(W, H);
        _light = new PixelLuces(W, H);
        _flames.Clear();
        Array.Copy(Base, _pal = new PixelColor[Base.Length], Base.Length);
        var bg = _bg;

        var r = new PixelRng(16);
        Masonry(bg, ref r);
        const int gap = 68;
        int n = (int)Math.Ceiling(W / (double)gap) + 1, off = (int)Math.Floor((W - n * gap) / 2.0);
        for (int i = 0; i < n; i++)
        {
            int x = off + i * gap + gap / 2;
            Window(bg, x, 26, 34, Hz - 34, ref r);
            if (i % 2 != 0) Banner(bg, x + gap / 2, 52, i % 4 == 1 ? Red : Tea);
            _light.Spot(x, 74, 42, 60, 2, .5);
            _light.Spot(x - 26, Hz + 40, 34, 26, 2, .75);
        }
        for (int i = 0; i <= n; i++) Column(bg, off + i * gap - 8, ref r);
        for (int i = 0; i <= n; i++)
            if (i % 2 != 0) Banner(bg, off + i * gap, 50, i % 4 == 1 ? Red : Tea);
        bg.Down(0, 0, W, 18, Wall, 1);
        bg.Down(0, 0, W, 10, Wall, 1);
        bg.Down(0, 10, W, 4, Wall, .5);
        bg.Down(0, 18, W, 6, Wall, .5);
        bg.Down(0, Hz - 6, W, 6, Wall, .5);
        Floor(bg, ref r);
        for (int i = 0; i < n; i++)
        {
            int x = off + i * gap + gap / 2, y = Hz + 2;   // brasero de pie bajo cada ventanal
            bg.Rect(x - 1, y - 18, 3, 18, Gold[1]);
            bg.Px(x - 1, y - 12, Gold[3]);
            bg.Rect(x - 6, y - 1, 13, 2, Gold[1]);
            bg.Rect(x - 5, y - 2, 11, 1, Gold[3]);
            bg.Poly(Gold[2], x - 8, y - 25, x + 9, y - 25, x + 5, y - 18, x - 4, y - 18);
            bg.Rect(x - 8, y - 25, 17, 1, Gold[4]);
            bg.Rect(x + 3, y - 24, 4, 3, Gold[1]);
            _flames.Add((x, y - 25, i));
            _light.Spot(x, y - 30, 58, 50, i % 2, 1);
            _light.Spot(x, y + 14, 74, 34, i % 2, .8);
        }
        for (int i = 0; i < 26; i++)
        {
            int x = r.Next(0, W), y = r.Next(Hz + 6, Hz + 60);
            int rw = r.Next(2, 6), rh = r.Next(1, 4);
            bg.Rect(x, y, rw, rh, Flo[2]);
            bg.Rect(x, y, 2, 1, Flo[5]);
            bg.Px(x + 1, y + 3, Flo[0]);
        }
        for (int p = 0; p < 3; p++) _boss[p] = Colossus(p);
        _bossX = (int)Boceto.Clamp(Math.Floor(W * .36), 30, W - 200);
        _bossY = Hz + 66;
        _partyX = (int)Math.Floor(W * .8);
        _partyY = Hz + 11;
        _light.Spot(_bossX + 60, Hz + 30, 110, 70, 3, .7);
        _light.Spot(_bossX + 58, Hz + 16, 56, 44, 4, .7);

        int ww = Math.Min(184, W - 90), wx = W - ww - 5, nw = Math.Min(92, wx - 84), left = nw > 50 ? wx - nw - 2 : wx;
        _hud = new Layer(left, H - 58, wx + ww - left, 47, _scale);
        _painted = null;
        _texts.Clear();
        _banner = new Layer(W / 2 - 100, 24, 200, 20, _scale);
        _banner.Panel(W / 2 - 100, 24, 200, 20);
        _banner.Commit();

        double u = _scale / dpi;
        _font8 = FormattableString.Invariant($"{8 * 1.5 * u}px VT323, monospace");
        _font9 = FormattableString.Invariant($"{9 * 1.5 * u}px VT323, monospace");
        _font11 = FormattableString.Invariant($"{11 * 1.5 * u}px VT323, monospace");
        _names = new[] { L.T("Procesador"), L.T("Memoria"), L.T("Gráficos"), L.T("Disco") };
        _moves = new[] { L.T("Corte Solar"), L.T("Tormenta de Bits"), L.T("Rayo Prisma"), L.T("Dentellada Veloz") };
        _bosses = new[] { L.T("Coloso de Bronce"), L.T("Coloso de Hielo"), L.T("Coloso de Brasa") };
        _down = L.T("Vencido");
        _slam = L.T("Derrumbe");
        _allOut = L.T("Los cuatro a la vez: Impulso Total");
        _victory = L.T("¡Victoria! El grupo sube de nivel");
        _noData = L.T("n/d");
    }

    // ---------- la sala ----------

    private void Masonry(PixelLienzo q, ref PixelRng r)
    {
        for (int y = 0; y < Hz; y += 8)
            for (int x = -(y / 8 % 2) * 9; x < W; x += 18)
            {
                int t = r.Next(0, 10);
                byte c = Wall[t < 2 ? 1 : t < 8 ? 2 : 3];
                q.Rect(x, y, 18, 8, c);
                q.Rect(x, y, 18, 1, Wall[3]);
                q.Rect(x, y + 7, 18, 1, Wall[1]);
                q.Rect(x + 17, y, 1, 8, Wall[1]);
                if (t == 5) { q.Line(x + 4, y + 2, x + 7, y + 5, Wall[1]); q.Px(x + 8, y + 5, Wall[1]); }
            }
    }

    /// <summary>Ventanal ojival con vidrio: el cielo sale de la paleta.</summary>
    private static void Window(PixelLienzo q, int x, int top, int w, int bot, ref PixelRng r)
    {
        int hw = w / 2, ap = (int)Math.Floor(w * .75);
        for (int y = top; y < bot; y++)
        {
            double k = (y - top) / (double)ap, half = k < 1 ? hw * Math.Sqrt(1 - (1 - k) * (1 - k)) : hw;
            for (int i = (int)Math.Ceiling(-half); i <= half; i++)
            {
                byte c;
                if (half - Math.Abs(i) < 3) c = i < 0 ? Wall[4] : Wall[1];
                else
                {
                    double v = (y - top) / (double)(bot - top) * 7;
                    int m = (int)Math.Floor(v);
                    c = Sky[Math.Min(7, PixelLienzo.Dither(x + i, y, v - m) ? m + 1 : m)];
                }
                q.Px(x + i, y, c);
            }
        }
        for (int i = 0; i < 7; i++)
        {
            int sx = x + r.Next(-hw + 5, hw - 4), sy = r.Next(top + 8, bot - 20);
            q.Px(sx, sy, Star[i % 2]);
        }
        q.Rect(x - 1, top + 4, 2, bot - top - 4, Wall[1]);
        q.Rect(x + 1, top + 4, 1, bot - top - 4, Wall[4]);
        for (int k = 0; k < 2; k++)
        {
            int y = k == 0 ? top + ap - 2 : (int)Math.Floor((top + ap + bot) / 2.0);
            q.Rect(x - hw + 3, y, w - 5, 2, Wall[1]);
            q.Rect(x - hw + 3, y + 2, w - 5, 1, Wall[4]);
        }
        int rose = top + (int)Math.Floor(ap * .62);
        q.Ellipse(x, rose, 6, 6, Wall[1]);
        q.Ellipse(x, rose, 4, 4, Sky[1]);
        q.Rect(x, rose - 4, 1, 9, Gold[2]);
        q.Rect(x - 4, rose, 9, 1, Gold[2]);
        q.Rect(x - hw - 2, bot, w + 5, 3, Wall[4]);
        q.Rect(x - hw - 2, bot + 3, w + 5, 2, Wall[1]);
    }

    private void Column(PixelLienzo q, int x, ref PixelRng r)
    {
        const int w = 15;
        q.Rect(x - 1, 0, w + 2, Hz, Wall[0]);
        for (int i = 0; i < w; i++)
        {
            double v = i / (double)w;
            int a = v < .1 ? 3 : v < .3 ? 5 : v < .5 ? 4 : v < .75 ? 3 : v < .9 ? 2 : 1;
            for (int y = 0; y < Hz; y++) q.Px(x + i, y, Wall[i % 4 == 3 ? Math.Max(0, a - 1) : a]);
        }
        ReadOnlySpan<int> rings = stackalloc int[] { Hz - 12, 5, 2, Hz - 7, 9, 4, 40, 4, 2, 36, 4, 4 };
        for (int k = 0; k < rings.Length; k += 3)
        {
            int y = rings[k], h = rings[k + 1], o = rings[k + 2];
            q.Rect(x - o, y, w + o * 2, h, Wall[3]);
            q.Rect(x - o, y, w + o * 2, 1, Wall[5]);
            q.Rect(x - o, y + h - 1, w + o * 2, 1, Wall[1]);
            q.Rect(x + w + o - 3, y, 3, h, Wall[2]);
        }
        for (int i = 0; i < 3; i++)
        {
            int y = r.Next(50, Hz - 26);
            int x0 = x + r.Next(1, 6), x1 = x + r.Next(5, 12), y1 = y + r.Next(3, 9);
            q.Line(x0, y, x1, y1, Wall[1]);
        }
        for (int i = 0; i < 9; i++)
        {
            int mx = x + r.Next(-3, 17), my = Hz + r.Next(-12, 1);
            q.Px(mx, my, Mos[r.Next(0, 3)]);
        }
    }

    /// <summary>Estandarte con un emblema propio: un circuito en forma de flor.</summary>
    private static void Banner(PixelLienzo q, int x, int y, byte[] col)
    {
        q.Rect(x - 11, y - 2, 23, 2, Gold[2]);
        q.Px(x - 12, y - 2, Gold[4]);
        q.Px(x + 12, y - 2, Gold[1]);
        for (int j = 0; j < 52; j++)
            for (int i = -9; i <= 9; i++)
            {
                if (j > 44 && Math.Abs(i) < (j - 44) * 1.2) continue;
                double f = Math.Sin(i * .7 + 1) * .5 + .5;
                q.Px(x + i, y + j, col[f > .75 ? 3 : f > .3 ? 2 : 1]);
            }
        for (int j = 0; j < 45; j++) { q.Px(x - 8, y + j, Gold[2]); q.Px(x + 8, y + j, Gold[2]); }
        for (int a = 0; a < 8; a++)
        {
            double c = Math.Cos(a * Boceto.TAU / 8), z = Math.Sin(a * Boceto.TAU / 8);
            q.Line(x + (int)Math.Floor(c * 3 + .5), y + 21 + (int)Math.Floor(z * 3 + .5),
                   x + (int)Math.Floor(c * 6 + .5), y + 21 + (int)Math.Floor(z * 6 + .5), Gold[3]);
        }
        q.Rect(x - 2, y + 19, 5, 5, Gold[3]);
        q.Rect(x - 1, y + 20, 3, 3, col[1]);
    }

    private void Floor(PixelLienzo q, ref PixelRng r)
    {
        int seed = r.Next(1, 9999);
        int Hash(int a, int b)
        {
            unchecked
            {
                int v = ((int)(a * 73856093L) ^ (int)(b * 19349663L) ^ seed) * 0x45d9f3b;
                v ^= v >>> 15;
                return (int)((uint)v % 100);
            }
        }
        int my = Hz + 52, mx = Cx + (int)Math.Floor(W * .1), rx = Math.Min(128, (int)Math.Floor(W * .3)), ry = (int)Math.Floor(rx * .29);
        for (int y = Hz; y < H; y++)
        {
            int d = y - Hz + 9;
            double v = 780.0 / d, rh = d * d / 780.0;
            int row = (int)Math.Floor(v);
            for (int x = 0; x < W; x++)
            {
                double u = (x - Cx) / (double)d * 3.1 + row % 2 * .5;
                int col = (int)Math.Floor(u);
                double fu = (u - col) * d / 3.1, fv = (v - row) * rh;
                int g = Hash(col, row), t = g < 18 ? 2 : g < 74 ? 3 : 4;
                bool far = d < 26;
                byte c = Flo[t];
                if (rh > 2.2 && (fu < 1 || fv < 1)) c = Flo[1];
                else if (rh > 4 && (fu < 2 || fv > rh - 1.2)) c = Flo[Math.Min(5, t + 1)];
                else if (g % 9 == 4 && PixelLienzo.Dither(x, y, .3)) c = Flo[t - 1];
                if (rh < 5) c = PixelLienzo.Dither(x, y, .5 + Math.Sin(col * 2.1 + row) * .3) ? Flo[3] : Flo[2];
                if (rh >= 2.4 && rh < 5 && fv < 1) c = Flo[2];
                if (far && PixelLienzo.Dither(x, y, .8 - d / 30.0)) c = Flo[1];
                if (rh > 3 && g < 9 && fu < 5 && PixelLienzo.Dither(x * 3, y, .6)) c = Mos[g % 3];
                double ex = (x - mx) / (double)rx, ey = (y - my) / (double)ry, q2 = Math.Sqrt(ex * ex + ey * ey);
                if (q2 < 1)
                {
                    double a = Math.Atan2(ey, ex), turn = a / Boceto.TAU * 16 + 16;
                    double st = Math.Abs(turn % 2 - 1), edge = .2 + .56 * st * Math.Sqrt(st);
                    byte m = q2 > .95 ? Gold[2]
                        : q2 > .84 ? ((int)(a / Boceto.TAU * 48 + 48) % 2 != 0 ? Tea[1] : Sto[3])
                        : q2 > .8 ? Gold[3]
                        : q2 < .1 ? Gold[4]
                        : q2 < .14 ? Gold[1]
                        : q2 < edge ? (st > .5 ? Red[2] : Red[1])
                        : Tea[(int)Math.Floor(turn / 2) % 2 != 0 ? 1 : 0];
                    if (Math.Abs(q2 - edge) < .025 && q2 > .14 && q2 < .8) m = Gold[2];
                    if (g < 26 && PixelLienzo.Dither(x, y, .25)) m = Flo[1];
                    c = m;
                }
                q.Px(x, y, c);
            }
        }
        q.Rect(0, Hz, W, 1, Wall[0]);
        q.Rect(0, Hz + 1, W, 1, Flo[0]);
        q.Shade(0, Hz + 2, W, 5, Flo[0], .55);
        q.Shade(0, Hz + 7, W, 6, Flo[0], .25);
    }

    // ---------- el coloso ----------

    /// <summary>Coloso de piedra y bronce mirando a la derecha; p = postura (0 quieto · 1 respira · 2 golpe).</summary>
    private static PixelLienzo Colossus(int p)
    {
        var q = new PixelLienzo(108, 96);
        int b = p == 1 ? 1 : 0;
        byte[] s = Sto[..5], g = Gold[..4];
        // pierna y brazo de atrás
        q.Limb(62, 66 + b, 9, 70, 84, 7, s.AsSpan(0, 4));
        q.Limb(66, 86, 7, 76, 89, 5, s.AsSpan(0, 4));
        if (p == 2)
        {
            q.Limb(66, 34, 8, 84, 26, 7, s);
            q.Limb(84, 26, 7, 95, 40, 8, s);
            q.Ball(97, 45, 9, 8, s);
        }
        else
        {
            q.Limb(68, 36 + b, 8, 82, 48 + b, 7, s);
            q.Limb(82, 48 + b, 7, 87, 62 + b, 8, s);
            q.Ball(88, 67 + b, 9, 8, s);
        }
        // faldón y cinturón
        for (int i = 0; i < 26; i++)
        {
            int h = 16 + (int)Math.Floor(Math.Sin(i * .9) * 3) + (i % 5 == 0 ? -5 : 0);
            for (int j = 0; j < h; j++) q.Px(35 + i, 62 + j + b, Red[(int)Math.Floor(Math.Sin(i * .8) * 1.4 + 1.7)]);
        }
        q.Limb(40, 66 + b, 10, 33, 84, 8, s);
        q.Limb(33, 86, 8, 42, 89, 6, s);
        for (int i = 0; i < 4; i++) q.Rect(27 + i * 5, 91, 3, 2, s[4]);
        q.Ball(50, 56 + b, 17, 13, s);
        q.Ball(50, 40 + b, 23, 18, s);
        // placas de bronce con remaches
        q.Limb(33, 60 + b, 4, 66, 61 + b, 4, g);
        q.Ball(50, 62 + b, 6, 6, g);
        q.Ball(50, 62 + b, 3, 3, Red);
        for (int a = -3; a <= 3; a++)
        {
            int x = 50 + a * 6;
            q.Limb(x, 26 + b + Math.Abs(a), 2, 50 + a * 5, 50 + b - Math.Abs(a) * 2, 2, a == 0 ? g : s.AsSpan(1));
        }
        q.Ball(52, 41 + b, 11, 11, g);
        q.Ball(52, 41 + b, 8, 8, s.AsSpan(0, 3));
        q.Ellipse(52, 41 + b, 6, 6, Heart[0]);
        q.Ellipse(52, 41 + b, 4, 4, Heart[1]);
        q.Ellipse(51, 40 + b, 2, 2, Heart[2]);
        // cabeza de piedra con placa de bronce, ranura de luz y cuernos enroscados
        q.Limb(54, 24 + b, 7, 60, 20 + b, 7, s);
        q.Ball(61, 17 + b, 9, 9, s);
        q.Limb(62, 23 + b, 5, 67, 25 + b, 4, s);
        q.Poly(g[2], 56, 10 + b, 63, 7 + b, 70, 11 + b, 71, 16 + b, 57, 15 + b);
        q.Poly(g[3], 57, 10 + b, 63, 8 + b, 69, 11 + b, 69, 13 + b, 57, 12 + b);
        q.Poly(g[1], 61, 17 + b, 67, 17 + b, 66, 27 + b, 63, 27 + b);
        q.Rect(63, 17 + b, 1, 9, g[3]);
        q.Rect(58, 15 + b, 13, 4, Ink);
        q.Rect(62, 16 + b, 3, 2, Heart[2]);
        q.Rect(67, 16 + b, 3, 2, Heart[2]);
        for (int i = 0; i < 4; i++) q.Rect(62 + i * 2, 25 + b, 1, 3, s[4]);
        for (int i = 0; i < 26; i++)
        {
            double a = -1.1 - i * .21, rr = 13 - i * .34, rd = 5 - i * .15;
            q.Ball(50 + Math.Cos(a) * rr * .95, 15 + b + Math.Sin(a) * rr, rd, rd, i % 4 == 3 ? s.AsSpan(1) : s.AsSpan(2));
        }
        // hombreras y brazo de adelante
        q.Ball(30, 30 + b, 13, 11, g);
        q.Ball(30, 28 + b, 9, 7, g.AsSpan(1));
        q.Limb(24, 22 + b, 3, 20, 13 + b, 1, s.AsSpan(2));
        q.Limb(32, 20 + b, 3, 31, 11 + b, 1, s.AsSpan(2));
        if (p == 2)
        {
            q.Limb(26, 38, 9, 14, 26, 8, s);
            q.Limb(14, 26, 8, 20, 10, 9, s);
            q.Ball(22, 6, 9, 7, s);
        }
        else
        {
            q.Limb(26, 40 + b, 9, 16, 54 + b, 8, s);
            q.Limb(16, 54 + b, 8, 20, 68 + b, 10, s);
            q.Ball(21, 74 + b, 10, 9, s);
            for (int i = 0; i < 4; i++) q.Limb(14 + i * 5, 78 + b, 2, 14 + i * 5, 81 + b, 2, s);
            q.Limb(9, 60 + b, 3, 28, 64 + b, 3, g);
        }
        var r = new PixelRng(77);
        for (int i = 0; i < 46; i++)
        {
            int x = r.Next(12, 92), y = r.Next(6, 88);
            if (Array.IndexOf(s, q.Get(x, y)) < 0) continue;
            q.Px(x, y, Mos[r.Next(0, 3)]);
            q.Px(x + 1, y, Mos[r.Next(0, 2)]);
            if (i % 3 == 0) q.Px(x, y + 1, Mos[0]);
        }
        for (int i = 0; i < 16; i++)
        {
            int x = r.Next(14, 90), y = r.Next(20, 84);
            if (Array.IndexOf(s, q.Get(x, y)) < 0 || Array.IndexOf(s, q.Get(x + 3, y + 3)) < 0) continue;
            int x1 = x + r.Next(1, 4), y1 = y + r.Next(2, 5);
            q.Line(x, y, x1, y1, s[1]);
        }
        // runas: se encienden con el núcleo
        string[] rows = { "101", "111", "010", "110", "011" };
        void Rune(int x, int y, int z)
        {
            for (int o = 0; o < rows.Length; o++)
                for (int i = 0; i < 3; i++)
                    if (rows[o][(i + z) % 3] == '1' && q.Get(x + i * 2, y + o * 2) != 0) q.Rect(x + i * 2, y + o * 2, 2, 2, Heart[1]);
        }
        Rune(34, 44 + b, 0);
        Rune(66, 42 + b, 1);
        if (p != 2) { Rune(16, 50 + b, 2); Rune(78, 52 + b, 0); }
        Rune(35, 72 + b, 1);
        Rune(66, 72 + b, 2);
        return q.Outline(Ink);
    }
}
