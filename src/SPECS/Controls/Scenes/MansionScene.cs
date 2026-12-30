namespace Specs.Controls;

/// <summary>
/// «Mansión de Medianoche»: una casa antigua vista en corte, en píxel art. Tormenta, velas y habitantes que no
/// duermen. Acá van la paleta, los muebles y las habitaciones; el armado está en MansionScene.Casa.cs y lo que se
/// mueve en MansionScene.Movil.cs.
/// </summary>
internal sealed partial class MansionScene : ILoadScene
{
    private static readonly PixelPaleta Pal = new();
    private static readonly byte Ink = Pal.Add("#07060d");
    private static readonly byte[]
        Sky = Pal.Add("#0b1020", "#121b30", "#1a2a42", "#253d54", "#335365", "#4a7079", "#6d9390"),
        Moon = Pal.Add("#d6e0c8", "#a9bca8", "#7f9a90"),
        Trees = Pal.Add("#080d18", "#0e1826", "#162635");
    private static readonly byte[][] Wal =
    {
        Pal.Add("#120c18", "#23162a", "#38223c", "#523350", "#6f4866"), Pal.Add("#0b1518", "#13262a", "#1d3a3c", "#2b524f", "#3f6d64"),
        Pal.Add("#170b0f", "#2f141b", "#4c2028", "#6c3035", "#8e4643"), Pal.Add("#13130f", "#262619", "#3e3d28", "#59573a", "#79754f"),
        Pal.Add("#0d1120", "#182038", "#263253", "#384870", "#50648d"),
    };
    private static readonly byte[]
        Woo = Pal.Add("#140b0c", "#2a1614", "#45251b", "#653824", "#8a5130", "#b27644"),
        Stn = Pal.Add("#14151d", "#22252f", "#363b45", "#515860", "#737c7e", "#99a29c"),
        Sla = Pal.Add("#0c1220", "#151f32", "#212f45", "#31455a", "#476070"),
        Gld = Pal.Add("#3d2412", "#74481c", "#b17a2c", "#e2b04c", "#ffe59a"),
        Red = Pal.Add("#23080f", "#4b101a", "#7d1d26", "#ad3432", "#d45c45"),
        Grn = Pal.Add("#0c1a14", "#17301f", "#28502e", "#44773c", "#6fa04f"),
        Blu = Pal.Add("#101a30", "#1d3152", "#31507a", "#5079a3"),
        Cre = Pal.Add("#2e2a30", "#5c555a", "#948a84", "#cabfa9", "#f2ead0"),
        Blk = Pal.Add("#0d0b14", "#1c1826", "#2f293c", "#4a4258"),
        Skin = Pal.Add("#1a2024", "#343f40", "#5a6862", "#879588", "#b9c3aa"),
        Earth = Pal.Add("#0d0a0f", "#1a1416", "#2a201d", "#3f3027");
    private static readonly byte Eye = Pal.Add("#ffd75a");
    private static readonly byte[]
        Gey = Pal.Add("#000001", "#000002"),
        Fla = Pal.Add("#c8371e", "#f27a22", "#ffc23e", "#fff3b0"),
        Can = Pal.Add("#000003", "#000004", "#000005", "#000006", "#000007", "#000008");
    private static readonly byte Rain = Pal.Add("#5d7c8c");

    private static readonly PixelColor[] Base = Pal.Colores();
    private static readonly bool[] Glow = Brillan();

    private static bool[] Brillan()
    {
        var g = new bool[256];
        foreach (byte[] ramp in new[] { Gey, Fla, Can })
            foreach (byte i in ramp) g[i] = true;
        g[Eye] = true;
        return g;
    }

    // lo que las habitaciones anotan para animar e iluminar
    private readonly List<(int X, int Y, int G, bool Big)> _candles = new();
    private readonly List<(int X, int Y, int G, bool Small)> _fires = new();
    private readonly List<(int X, int Y, int G)> _chandeliers = new();
    private readonly List<(int X, int Y, int X2)> _eyes = new();
    private (int X, int Y)? _clock;

    private static int Floor(double v) => (int)Math.Floor(v);

    // ---------- muebles ----------

    private static void Wood(PixelLienzo q, int x, int y, int w, int h, byte[] c)
    {
        q.Rect(x, y, w, h, c[2]);
        q.Rect(x, y, w, 1, c[4]);
        q.Rect(x, y, 1, h, c[3]);
        q.Rect(x + w - 1, y, 1, h, c[1]);
        q.Rect(x, y + h - 1, w, 1, c[1]);
    }

    private static void Wallpaper(PixelLienzo q, int x, int y, int w, int h, byte[] c, int k)
    {
        q.Rect(x, y, w, h, c[2]);
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                bool v;
                if (k == 0)
                {
                    int a = i % 12, b = (j + i / 12 % 2 * 8) % 16;
                    v = Math.Abs(a - 6) + Math.Abs(b - 8) == 5 || (a == 6 && b > 5 && b < 11);
                }
                else if (k == 1) v = i % 10 < 4;
                else if (k == 2)
                {
                    int a = i % 9, b = (j + i / 9 % 2 * 5) % 10;
                    v = (a - 4) * (a - 4) + (b - 4) * (b - 4) < 4;
                }
                else if (k == 3) v = i % 14 == 0 || j % 14 == 0;
                else v = (i + j) % 11 == 0 || (i - j + 1100) % 11 == 0;
                if (v) q.Px(x + i, y + j, c[3]);
            }
        q.Down(x, y, w, 5, c, .8);
        q.Down(x, y, 4, h, c, .6);
        q.Down(x + w - 4, y, 4, h, c, .6);
    }

    private static void Wainscot(PixelLienzo q, int x, int y, int w, int h)
    {
        q.Rect(x, y, w, h, Woo[2]);
        q.Rect(x, y - 1, w, 2, Woo[4]);
        q.Rect(x, y + 1, w, 1, Woo[1]);
        q.Rect(x, y + h - 3, w, 3, Woo[1]);
        for (int i = 3; i + 11 < w; i += 14)
        {
            q.Rect(x + i, y + 4, 11, h - 9, Woo[1]);
            q.Rect(x + i + 1, y + 5, 10, h - 10, Woo[2]);
            q.Rect(x + i + 1, y + h - 6, 10, 1, Woo[3]);
            q.Rect(x + i + 10, y + 5, 1, h - 10, Woo[3]);
        }
    }

    /// <summary>Ventana con cortinas; el cielo es el mismo de afuera.</summary>
    private static void Window(PixelLienzo q, int x, int y, int w, int h, byte[] cloth)
    {
        q.Rect(x - 2, y - 2, w + 4, h + 4, Woo[1]);
        q.Rect(x - 2, y - 2, w + 4, 1, Woo[4]);
        q.VRamp(x, y, w, h, Sky[3], Sky[4], Sky[5], Sky[5]);
        int m = x + w / 2;
        for (int i = 0; i < 5; i++) q.Line(m - 6 + i * 3, y + h, m - 8 + i * 4, y + h - 9 - i * 7 % 6, Trees[1]);
        q.Rect(m, y, 1, h, Woo[1]);
        q.Rect(x, y + Floor(h * .4), w, 1, Woo[1]);
        q.Rect(x, y + Floor(h * .7), w, 1, Woo[1]);
        for (int j = 0; j < h + 8; j++)
        {
            int o = Floor(4 + Math.Sin(j * .16) * 2 + (j < h * .6 ? 0 : (j - h * .6) * .22));
            for (int i = 0; i < o + 2; i++)
            {
                q.Px(x - 4 + i, y - 4 + j, cloth[i % 3 == 0 ? 1 : i % 3 == 1 ? 3 : 2]);
                q.Px(x + w + 3 - i, y - 4 + j, cloth[i % 3 == 0 ? 1 : i % 3 == 1 ? 2 : 3]);
            }
        }
        q.Rect(x - 6, y - 5, w + 12, 2, Gld[1]);
        q.Rect(x - 6, y - 5, w + 12, 1, Gld[3]);
        for (int i = 0; i < w + 6; i++)
        {
            int d = 3 + Floor(Math.Abs(Math.Sin(i * .42)) * 4);
            for (int j = 0; j < d; j++) q.Px(x - 3 + i, y - 3 + j, cloth[j == d - 1 ? 1 : 3]);
        }
        q.Rect(x - 3, y + h + 2, w + 6, 2, Woo[3]);
    }

    private void Frame(PixelLienzo q, int x, int y, int w, int h, int kind)
    {
        q.Rect(x - 1, y - 1, w + 3, h + 3, Ink);
        q.Rect(x - 1, y - 1, w + 2, h + 2, Gld[1]);
        q.Rect(x - 1, y - 1, w + 2, 1, Gld[3]);
        q.Rect(x - 1, y - 1, 1, h + 2, Gld[2]);
        q.Rect(x, y, w, h, Blk[1]);
        if (kind == 1)
        {
            int ground = Floor(h * .6);
            q.VRamp(x, y, w, ground, Sky[3], Sky[5], Cre[3]);
            q.Rect(x, y + ground, w, h - ground, Grn[1]);
            q.Poly(Grn[2], x, y + h, x, y + Floor(h * .7), x + Floor(w * .4), y + Floor(h * .5), x + w, y + Floor(h * .8), x + w, y + h);
            q.Ellipse(x + Floor(w * .72), y + Floor(h * .3), 2, 2, Gld[4]);
            return;
        }
        // retrato: se dibuja aparte para que no se salga del marco
        var z = new PixelLienzo(w, h);
        int m = w / 2, head = Floor(h * .36);
        bool man = kind == 0;
        z.VRamp(0, 0, w, h, Woo[0], Woo[1], Woo[2]);
        z.Ball(m, h + 3, w * .52, h * .5, man ? Red : Blu);
        z.Rect(m - 1, Floor(h * .58), 3, 3, Cre[4]);
        z.Limb(m, Floor(h * .5), 2, m, Floor(h * .6), 2, Skin);
        z.Ball(m, head, 4, 5, Skin);
        if (man)
        {
            z.Ball(m + 1, head - 4, 5, 2, Blk);
            z.Rect(m - 4, head + 3, 8, 3, Blk[2]);
        }
        else
        {
            z.Ball(m, head - 4, 5, 3, Cre);
            z.Rect(m - 6, head - 3, 2, 9, Cre[3]);
            z.Rect(m + 4, head - 3, 2, 9, Cre[2]);
        }
        z.Px(m - 2, head, Ink);
        z.Px(m + 1, head, Ink);
        q.Draw(z, x, y);
        _eyes.Add((x + m - 2, y + head, x + m + 1));
    }

    private void Candle(PixelLienzo q, int x, int y, int g, bool big = false)
    {
        q.Rect(x, y - 4, 2, 4, Cre[4]);
        q.Rect(x + 1, y - 4, 1, 4, Cre[3]);
        _candles.Add((x, y - 5, g, big));
    }

    private void Sconce(PixelLienzo q, int x, int y, int g)
    {
        q.Rect(x - 1, y, 4, 2, Gld[3]);
        q.Rect(x, y + 2, 2, 4, Gld[2]);
        q.Px(x, y + 6, Gld[1]);
        Candle(q, x, y, g);
    }

    private static void Shelf(PixelLienzo q, int x, int y, int w, int h, ref PixelRng r)
    {
        q.Rect(x, y, w, h, Woo[1]);
        q.Rect(x, y, w, 2, Woo[4]);
        q.Rect(x, y, 2, h, Woo[3]);
        q.Rect(x + w - 2, y, 2, h, Woo[1]);
        byte[][] books = { Red, Grn, Blu, Woo, Gld, Blk };
        for (int j = y + 3; j + 11 <= y + h; j += 12)
        {
            q.Rect(x + 2, j, w - 4, 10, Blk[0]);
            q.Rect(x + 2, j + 10, w - 4, 2, Woo[3]);
            q.Rect(x + 2, j + 11, w - 4, 1, Woo[1]);
            for (int i = x + 3; i < x + w - 4;)
            {
                int v = r.Next(0, 12), bw = r.Next(1, 4), bh = r.Next(6, 10);
                byte[] c = books[r.Next(0, 6)];
                if (v == 0) { q.Ball(i + 3, j + 6, 3, 3, Cre); i += 8; continue; }
                if (v == 1) { i += 3; continue; }
                q.Rect(i, j + 10 - bh, bw, bh, c[2]);
                q.Rect(i, j + 10 - bh, 1, bh, c[3]);
                if (bw > 1) q.Px(i, j + 12 - bh, Gld[2]);
                i += bw + (r.Next(0, 5) != 0 ? 0 : 1);
            }
        }
    }

    private void Fireplace(PixelLienzo q, int x, int y, int g)
    {
        q.Rect(x - 4, y - 38, 44, 4, Stn[4]);
        q.Rect(x - 4, y - 38, 44, 1, Stn[5]);
        q.Rect(x - 4, y - 35, 44, 1, Stn[1]);
        q.Rect(x - 2, y - 34, 40, 34, Stn[3]);
        for (int j = 0; j < 34; j += 6)
            for (int i = j % 12 != 0 ? 0 : 5; i < 40; i += 10)
            {
                q.Rect(x - 2 + i, y - 34 + j, 1, 6, Stn[2]);
                q.Rect(x - 2, y - 34 + j, 40, 1, Stn[2]);
            }
        q.Rect(x + 5, y - 25, 26, 25, Blk[0]);
        for (int i = 0; i < 26; i++)
        {
            int d = Floor(Math.Abs(i - 13) / 13.0 * Math.Abs(i - 13) / 13 * 5);
            q.Rect(x + 5 + i, y - 25, 1, d, Stn[2]);
        }
        q.Rect(x + 8, y - 4, 20, 3, Woo[2]);
        q.Rect(x + 11, y - 6, 14, 2, Woo[1]);
        q.Rect(x, y - 2, 36, 2, Stn[4]);
        _fires.Add((x + 18, y - 5, g, false));
        Candle(q, x + 1, y - 38, g);
        Candle(q, x + 33, y - 38, g);
        q.Rect(x + 13, y - 45, 9, 7, Gld[2]);
        q.Ellipse(x + 17, y - 42, 3, 3, Cre[4]);
        q.Line(x + 17, y - 42, x + 17, y - 44, Ink);
        q.Line(x + 17, y - 42, x + 19, y - 42, Ink);
    }

    private static void Chair(PixelLienzo q, int x, int y, byte[] c, bool flip)
    {
        void Part(int i, int j, int w, int h, byte col) => q.Rect(flip ? x - i - w : x + i, y + j, w, h, col);
        Part(0, -20, 4, 20, c[1]);
        Part(1, -20, 2, 13, c[3]);
        Part(0, -9, 14, 5, c[2]);
        Part(0, -9, 14, 1, c[4]);
        Part(1, -4, 2, 4, Woo[1]);
        Part(11, -4, 2, 4, Woo[1]);
    }

    private void Armor(PixelLienzo q, int x, int y)
    {
        q.Limb(x - 2, y - 14, 2, x - 3, y - 2, 2, Stn);
        q.Limb(x + 3, y - 14, 2, x + 3, y - 2, 2, Stn);
        q.Ball(x, y - 22, 6, 8, Stn);
        q.Limb(x - 6, y - 26, 2, x - 7, y - 15, 1.6, Stn);
        q.Limb(x + 6, y - 26, 2, x + 7, y - 15, 1.6, Stn);
        q.Ball(x, y - 34, 4, 5, Stn);
        q.Rect(x - 4, y - 35, 6, 1, Ink);
        q.Limb(x + 1, y - 39, 1.5, x + 4, y - 44, 1, Red);
        q.Rect(x - 9, y - 46, 1, 46, Woo[3]);
        q.Poly(Stn[5], x - 11, y - 46, x - 8, y - 52, x - 6, y - 46);
        q.Rect(x - 7, y - 1, 14, 2, Stn[1]);
        _eyes.Add((x - 3, y - 35, x - 1));
    }

    // ---------- habitaciones (x, y del piso, ancho, alto, grupo de luz) ----------

    private void Ground(int room, PixelLienzo q, int x, int y, int w, int h, int g, ref PixelRng r)
    {
        switch (room)
        {
            case 0:   // biblioteca con hogar
                Wallpaper(q, x, y - h, w, h, Wal[1], 0);
                Wainscot(q, x, y - 20, w, 20);
                Shelf(q, x + 2, y - h + 6, Floor(w * .3), h - 6, ref r);
                Fireplace(q, x + Floor(w * .4), y, g);
                Frame(q, x + Floor(w * .4) + 8, y - h + 6, 20, 15, 1);
                if (w > 76)
                {
                    int cx = x + w - 5;
                    Chair(q, cx, y, Red, true);
                    q.Ball(cx - 2, y - 24, 0, 0, Red);
                }
                Sconce(q, x + Floor(w * .34), y - 44, g);
                q.Rect(x + Floor(w * .32), y - 1, Floor(w * .6), 1, Red[3]);
                break;
            case 1:   // escalera
            {
                Wallpaper(q, x, y - h, w, h, Wal[2], 1);
                Wainscot(q, x, y - 20, w, 20);
                const int st = 11, sw = 5;
                for (int i = 0; i < st; i++)
                {
                    int sx = x + w - 4 - (st - i) * sw, sy = y - (i + 1) * (h / st);
                    q.Rect(sx, sy, x + w - sx, y - sy, Woo[1]);
                    q.Rect(sx, sy, sw + 1, 2, Woo[4]);
                    q.Rect(sx, sy, sw - 1, 1, Red[4]);
                    q.Rect(sx + 1, sy + 2, sw - 2, h / st - 2, Red[2]);
                }
                for (int i = 0; i < st; i++)
                {
                    int sx = x + w - 4 - (st - i) * sw + 2, sy = y - (i + 1) * (h / st);
                    q.Rect(sx, sy - 12, 1, 12, Woo[3]);
                }
                q.Line(x + w - 4 - st * sw + 1, y - 18, x + w - 2, y - h - 10 + 2, Woo[5]);
                q.Line(x + w - 4 - st * sw + 1, y - 17, x + w - 2, y - h - 9 + 2, Woo[2]);
                q.Rect(x + w - 6 - st * sw, y - 22, 3, 22, Woo[4]);
                q.Ball(x + w - 5 - st * sw, y - 24, 2, 2, Gld);
                int cx = x + 13;
                Wood(q, cx - 6, y - 50, 13, 50, Woo);
                q.Poly(Woo[3], cx - 8, y - 50, cx + 9, y - 50, cx, y - 57);
                q.Ellipse(cx, y - 42, 4, 4, Cre[4]);
                q.Rect(cx - 3, y - 34, 7, 24, Blk[0]);
                _clock = (cx, y - 34);
                q.Line(cx, y - 42, cx, y - 45, Ink);
                q.Line(cx, y - 42, cx + 1, y - 44, Ink);
                Frame(q, x + 27, y - 52, 17, 22, 0);
                Sconce(q, x + 24, y - 40, g);
                if (w > 88) Armor(q, x + 36, y);
                break;
            }
            case 2:   // comedor
            {
                Wallpaper(q, x, y - h, w, h, Wal[4], 2);
                Wainscot(q, x, y - 20, w, 20);
                int m = x + w / 2;
                Window(q, x + 8, y - 58, 16, 34, Red);
                if (w > 80) Window(q, x + w - 25, y - 58, 16, 34, Red);
                _chandeliers.Add((m, y - h, g));
                int tw = Floor(w * .62), tx = m - tw / 2;
                Chair(q, tx - 7, y, Red, false);
                Chair(q, tx + tw + 7, y, Red, true);
                q.Rect(tx, y - 16, tw, 3, Cre[4]);
                q.Rect(tx, y - 14, tw, 5, Cre[3]);
                for (int i = 0; i < tw; i += 6) q.Poly(Cre[2], tx + i, y - 9, tx + i + 6, y - 9, tx + i + 3, y - 6);
                q.Rect(tx + 3, y - 9, 3, 9, Woo[2]);
                q.Rect(tx + tw - 6, y - 9, 3, 9, Woo[2]);
                for (int i = 7; i < tw - 6; i += 12)
                {
                    q.Rect(tx + i, y - 17, 6, 1, Stn[5]);
                    q.Rect(tx + i + 7, y - 20, 2, 4, Blu[3]);
                }
                for (int o = -9; o <= 9; o += 9)
                {
                    int top = y - 21 - (o != 0 ? 0 : 3);
                    q.Rect(m + o, top, 1, 5 + (o != 0 ? 0 : 3), Gld[3]);
                    Candle(q, m + o, top, g, true);
                }
                q.Rect(m - 9, y - 21, 19, 1, Gld[2]);
                q.Ball(m - 20, y - 19, 4, 3, Red);
                break;
            }
            case 3:   // cocina
            {
                Wallpaper(q, x, y - h, w, h, Wal[3], 3);
                q.Rect(x, y - 4, w, 4, Woo[1]);
                int stove = Floor(w * .46);
                Wood(q, x + 4, y - 24, stove, 24, Stn);
                q.Rect(x + 7, y - 16, 14, 12, Blk[0]);
                _fires.Add((x + 14, y - 5, g, true));
                q.Rect(x + 3, y - 26, stove + 2, 3, Stn[4]);
                q.Ball(x + 12, y - 31, 6, 5, Blk);
                q.Rect(x + 6, y - 35, 12, 1, Blk[3]);
                q.Rect(x + 9, y - h, 7, h - 44, Stn[2]);
                q.Rect(x + 9, y - h, 2, h - 44, Stn[4]);
                for (int i = 0; i < 5; i++)
                {
                    int px = x + Floor(w * .5) + i * 7;
                    if (px > x + w - 8) break;
                    q.Rect(px, y - 52, 1, 4, Gld[1]);
                    q.Ball(px, y - 44 + i % 2 * 2, 3, 3 + i % 2, i % 2 != 0 ? Gld : Stn);
                }
                q.Rect(x + Floor(w * .48), y - 53, stove, 1, Woo[4]);
                Wood(q, x + Floor(w * .56), y - 18, Floor(w * .4), 4, Woo);
                q.Rect(x + Floor(w * .58), y - 14, 2, 14, Woo[2]);
                q.Rect(x + Floor(w * .93), y - 14, 2, 14, Woo[2]);
                q.Ball(x + Floor(w * .7), y - 21, 3, 3, Grn);
                q.Rect(x + Floor(w * .8), y - 24, 3, 6, Blu[3]);
                Candle(q, x + Floor(w * .9), y - 18, g);
                Sconce(q, x + Floor(w * .42), y - 46, g);
                break;
            }
            default:   // invernadero
                q.VRamp(x, y - h, w, h, Sky[2], Sky[3], Sky[4], Sky[5]);
                for (int i = 0; i <= w; i += 13) q.Rect(x + i, y - h, 1, h, Stn[4]);
                for (int j = 0; j < h; j += 16) q.Rect(x, y - h + j, w, 1, Stn[4]);
                for (int i = 0; i < 9; i++)
                {
                    int px = x + r.Next(6, w - 6), a = r.Next(20, 52);
                    q.Limb(px, y - 6, 2, px + r.Next(-4, 5), y - a, 1, Grn);
                    for (int j = 0; j < 6; j++)
                    {
                        int bx = px + r.Next(-8, 9), by = y - a + r.Next(-6, 12);
                        q.Ball(bx, by, 4, 2, Grn);
                    }
                    if (i % 3 == 0) q.Ball(px, y - a - 3, 3, 3, Red);
                    Wood(q, px - 5, y - 8, 10, 8, Woo);
                }
                Sconce(q, x + w / 2, y - 40, g);
                break;
        }
    }

    private void Upper(int room, PixelLienzo q, int x, int y, int w, int h, int g, ref PixelRng r)
    {
        switch (room)
        {
            case 0:   // dormitorio
                Wallpaper(q, x, y - h, w, h, Wal[0], 0);
                Wainscot(q, x, y - 14, w, 14);
                Window(q, x + w - 24, y - 44, 15, 28, Blu);
                q.Rect(x + 5, y - 46, 3, 46, Woo[3]);
                q.Rect(x + 50, y - 42, 3, 42, Woo[3]);
                q.Rect(x + 3, y - 47, 52, 5, Red[2]);
                for (int i = 0; i < 52; i += 4) q.Poly(Red[3], x + 3 + i, y - 42, x + 7 + i, y - 42, x + 5 + i, y - 39);
                q.Rect(x + 8, y - 14, 42, 8, Red[2]);
                q.Rect(x + 8, y - 14, 42, 2, Red[4]);
                q.Ball(x + 14, y - 16, 6, 3, Cre);
                q.Rect(x + 8, y - 6, 42, 3, Woo[2]);
                Sconce(q, x + 57, y - 32, g);
                break;
            case 1:   // galería de retratos
                Wallpaper(q, x, y - h, w, h, Wal[2], 2);
                Wainscot(q, x, y - 14, w, 14);
                for (int i = 0, a = x + 7; a + 18 < x + w; i++, a += 27) Frame(q, a, y - 42 + i % 2 * 2, 15 + i % 2 * 4, 20, i % 3);
                Sconce(q, x + 26, y - 30, g);
                if (w > 70) Sconce(q, x + 54, y - 30, g);
                q.Rect(x + 3, y - 1, w - 6, 1, Red[4]);
                break;
            case 2:   // estudio con telescopio
            {
                Wallpaper(q, x, y - h, w, h, Wal[1], 4);
                Wainscot(q, x, y - 14, w, 14);
                Shelf(q, x + 3, y - 40, 24, 40, ref r);
                Window(q, x + w - 26, y - 44, 17, 28, Grn);
                int m = x + Floor(w * .5);
                q.Limb(m - 5, y - 26, 3, m + 9, y - 35, 2.4, Gld);
                q.Line(m, y - 28, m - 6, y - 1, Woo[4]);
                q.Line(m, y - 28, m + 6, y - 1, Woo[3]);
                q.Line(m, y - 28, m, y - 1, Woo[2]);
                Candle(q, x + 14, y - 40, g);
                break;
            }
            case 3:
                Wallpaper(q, x, y - h, w, h, Wal[4], 3);
                Wainscot(q, x, y - 14, w, 14);
                q.Ball(x + 20, y - 8, 15, 7, Cre);
                q.Rect(x + 4, y - 15, 32, 7, Wal[4][2]);
                q.Rect(x + 4, y - 9, 32, 2, Cre[4]);
                Frame(q, x + w - 25, y - 42, 14, 24, 2);
                Sconce(q, x + 40, y - 30, g);
                break;
            default:
                Wallpaper(q, x, y - h, w, h, Wal[3], 1);
                Wainscot(q, x, y - 14, w, 14);
                Window(q, x + w / 2 - 8, y - 44, 16, 28, Red);
                Wood(q, x + 5, y - 30, 18, 30, Woo);
                Wood(q, x + w - 22, y - 18, 16, 18, Woo);
                Candle(q, x + w - 14, y - 18, g);
                break;
        }
    }
}
