using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Specs.Controls;

/// <summary>
/// Escena «Ciudad Pixel Nocturna»: pixel art auténtico. Se dibuja píxel por píxel en un búfer de baja resolución
/// (sin suavizado) y se amplía con un factor ENTERO a la resolución real de la pantalla, así cada píxel lógico es un
/// bloque nítido de k×k píxeles reales (antes se ampliaba con filtrado y se veía borroso).
/// </summary>
public static class PixelCityScene
{
    private sealed class Rng   // xorshift32 determinístico
    {
        private uint _x;
        public Rng(uint seed) => _x = seed == 0 ? 1 : seed;
        public uint Next() { uint x = _x; x ^= x << 13; x ^= x >> 17; x ^= x << 5; return _x = x; }
        public int Range(int a, int b) => a + (int)(Next() % (uint)Math.Max(1, b - a));
        public bool Chance(double p) => Next() % 10000 < p * 10000;
    }

    private static readonly Dictionary<char, string[]> Font = new()
    {
        ['A'] = new[] { "010", "101", "111", "101", "101" }, ['B'] = new[] { "110", "101", "110", "101", "110" },
        ['C'] = new[] { "011", "100", "100", "100", "011" }, ['D'] = new[] { "110", "101", "101", "101", "110" },
        ['E'] = new[] { "111", "100", "110", "100", "111" }, ['H'] = new[] { "101", "101", "111", "101", "101" },
        ['I'] = new[] { "111", "010", "010", "010", "111" }, ['L'] = new[] { "100", "100", "100", "100", "111" },
        ['N'] = new[] { "101", "111", "111", "111", "101" }, ['O'] = new[] { "010", "101", "101", "101", "010" },
        ['P'] = new[] { "110", "101", "110", "100", "100" }, ['R'] = new[] { "110", "101", "110", "101", "101" },
        ['S'] = new[] { "011", "100", "010", "001", "110" }, ['T'] = new[] { "111", "010", "010", "010", "010" },
        ['U'] = new[] { "101", "101", "101", "101", "111" }, ['Z'] = new[] { "111", "001", "010", "100", "111" },
        ['2'] = new[] { "110", "001", "010", "100", "111" }, ['4'] = new[] { "101", "101", "111", "001", "001" },
        [' '] = new[] { "000", "000", "000", "000", "000" },
    };

    private readonly struct C3
    {
        public readonly float R, G, B;
        public C3(float r, float g, float b) { R = r; G = g; B = b; }
        public static C3 Hex(string h)
        {
            h = h.TrimStart('#');
            return new C3(Convert.ToInt32(h[..2], 16), Convert.ToInt32(h.Substring(2, 2), 16), Convert.ToInt32(h.Substring(4, 2), 16));
        }
        public C3 Lighter(int d) => new(Math.Min(255, R + d), Math.Min(255, G + d), Math.Min(255, B + d));
    }

    private sealed class Canvas
    {
        public readonly int W, H;
        public readonly float[] P;
        public Canvas(int w, int h) { W = w; H = h; P = new float[w * h * 3]; }

        public void Px(int x, int y, C3 c, float a = 1f)
        {
            if ((uint)x >= (uint)W || (uint)y >= (uint)H) return;
            int i = (y * W + x) * 3;
            P[i] = P[i] * (1 - a) + c.R * a; P[i + 1] = P[i + 1] * (1 - a) + c.G * a; P[i + 2] = P[i + 2] * (1 - a) + c.B * a;
        }

        public void Rect(int x, int y, int w, int h, C3 c, float a = 1f)
        {
            int x0 = Math.Max(0, x), y0 = Math.Max(0, y), x1 = Math.Min(W, x + w), y1 = Math.Min(H, y + h);
            for (int yy = y0; yy < y1; yy++)
                for (int xx = x0; xx < x1; xx++) Px(xx, yy, c, a);
        }

        public void Text(string t, int x, int y, C3 c)
        {
            for (int i = 0; i < t.Length; i++)
            {
                var g = Font.TryGetValue(t[i], out var gl) ? gl : Font[' '];
                for (int r = 0; r < 5; r++)
                    for (int k = 0; k < 3; k++)
                        if (g[r][k] == '1') Px(x + i * 4 + k, y + r, c);
            }
        }
    }

    /// <summary>Genera la escena para un área de <paramref name="widthDip"/>×<paramref name="heightDip"/> DIP.</summary>
    public static BitmapSource Build(double widthDip, double heightDip, double dpiScale)
    {
        // Tamaño del «píxel» de pixel art: ~4 DIP, redondeado a un número entero de píxeles reales.
        int k = Math.Max(2, (int)Math.Round(4 * dpiScale));
        int devW = (int)Math.Ceiling(widthDip * dpiScale), devH = (int)Math.Ceiling(heightDip * dpiScale);
        int W = Math.Max(40, (devW + k - 1) / k), H = Math.Max(30, (devH + k - 1) / k);

        var cv = Draw(W, H);

        // Ampliación entera (vecino más cercano) a BGRA.
        int outW = W * k, outH = H * k, stride = outW * 4;
        var bgra = new byte[stride * outH];
        for (int y = 0; y < H; y++)
        {
            int rowStart = y * k * stride;
            for (int x = 0; x < W; x++)
            {
                int i = (y * W + x) * 3;
                byte r = (byte)Math.Clamp(cv.P[i], 0, 255), g = (byte)Math.Clamp(cv.P[i + 1], 0, 255), b = (byte)Math.Clamp(cv.P[i + 2], 0, 255);
                for (int dx = 0; dx < k; dx++)
                {
                    int o = rowStart + (x * k + dx) * 4;
                    bgra[o] = b; bgra[o + 1] = g; bgra[o + 2] = r; bgra[o + 3] = 255;
                }
            }
            for (int dy = 1; dy < k; dy++)
                Buffer.BlockCopy(bgra, rowStart, bgra, rowStart + dy * stride, stride);
        }
        var bmp = BitmapSource.Create(outW, outH, 96 * dpiScale, 96 * dpiScale, PixelFormats.Bgra32, null, bgra, stride);
        bmp.Freeze();
        return bmp;
    }

    private static Canvas Draw(int W, int H)
    {
        var cv = new Canvas(W, H);
        var R = new Rng(1987);
        int horizon = (int)(H * 0.80), sideH = Math.Max(4, H / 22), roadY = horizon + sideH;

        // --- cielo en bandas con tramado ---
        string[] bands = { "#07041A", "#0C0726", "#130A33", "#1C0E42", "#28124F", "#38165A", "#4A1B62" };
        int bh = Math.Max(1, horizon / bands.Length);
        for (int i = 0; i < bands.Length; i++)
        {
            int y0 = i * bh, y1 = i == bands.Length - 1 ? horizon : (i + 1) * bh;
            cv.Rect(0, y0, W, y1 - y0, C3.Hex(bands[i]));
            if (i + 1 < bands.Length)
            {
                var nxt = C3.Hex(bands[i + 1]);
                foreach (int yy in new[] { y1 - 2, y1 - 1 })
                    for (int x = yy % 2; x < W; x += 2) cv.Px(x, yy, nxt);
            }
        }

        // --- estrellas ---
        string[] starCols = { "#FFFFFF", "#BFD9FF", "#FFE9B0" };
        for (int n = 0; n < W * H / 450; n++)
        {
            int x = R.Range(0, W), y = R.Range(0, (int)(horizon * 0.55));
            cv.Px(x, y, C3.Hex(starCols[R.Range(0, 3)]), 0.6f + R.Range(0, 40) / 100f);
        }

        // --- luna con halo tramado ---
        int mr = Math.Max(5, H / 20), mx = (int)(W * 0.82), my = (int)(H * 0.14);
        for (int y = -mr; y <= mr; y++)
            for (int x = -mr; x <= mr; x++)
                if (x * x + y * y <= mr * mr)
                {
                    cv.Px(mx + x, my + y, C3.Hex("#FFF3C8"));
                    double cx = x + mr / 3, cy = y - mr / 4;
                    if (cx * cx + cy * cy <= (mr * 0.55) * (mr * 0.55)) cv.Px(mx + x, my + y, C3.Hex("#E9D9A6"));
                }
        for (int y = -mr - 3; y <= mr + 3; y++)
            for (int x = -mr - 3; x <= mr + 3; x++)
            {
                int d = x * x + y * y;
                if (mr * mr < d && d <= (mr + 3) * (mr + 3) && ((x + y) & 1) == 0) cv.Px(mx + x, my + y, C3.Hex("#FFF3C8"), 0.25f);
            }

        // --- capa lejana: siluetas con ventanitas y balizas ---
        string[] farWin = { "#FFD27A", "#9FE8FF", "#FFB0E0" };
        int bx = -R.Range(0, 6);
        while (bx < W)
        {
            int bw = R.Range(Math.Max(6, W / 40), Math.Max(10, W / 16)), bht = R.Range((int)(H * 0.22), (int)(H * 0.48));
            int top = horizon - bht;
            cv.Rect(bx, top, bw, bht, C3.Hex("#160F38"));
            if (R.Chance(0.3)) { cv.Rect(bx + bw / 2, top - R.Range(3, 8), 1, 8, C3.Hex("#160F38")); cv.Px(bx + bw / 2, top - 8, C3.Hex("#FF3355")); }
            for (int wy = top + 3; wy < horizon - 2; wy += 3)
                for (int wx = bx + 2; wx < bx + bw - 1; wx += 2)
                    if (R.Chance(0.16)) cv.Px(wx, wy, C3.Hex(farWin[R.Range(0, 3)]), 0.85f);
            bx += bw + R.Range(0, 3);
        }

        // --- capa media: edificios con borde iluminado por la luna, tanques de agua y escaleras de incendio ---
        string[] midBody = { "#231A4E", "#2A1F5A", "#1F1846" };
        string[] midWin = { "#FFD27A", "#FFE6A8", "#8FE3FF" };
        bx = -R.Range(0, 10);
        while (bx < W)
        {
            int bw = R.Range(Math.Max(12, W / 20), Math.Max(20, W / 9)), bht = R.Range((int)(H * 0.30), (int)(H * 0.58));
            int top = horizon - bht;
            var body = C3.Hex(midBody[R.Range(0, 3)]);
            cv.Rect(bx, top, bw, bht, body);
            cv.Rect(bx, top, 1, bht, body.Lighter(28));
            cv.Rect(bx, top, bw, 1, body.Lighter(18));
            for (int wy = top + 4; wy < horizon - 10; wy += 5)
                for (int wx = bx + 3; wx < bx + bw - 3; wx += 4)
                {
                    bool lit = R.Chance(0.32);
                    var c = lit ? C3.Hex(midWin[R.Range(0, 3)]) : C3.Hex("#151033");
                    cv.Rect(wx, wy, 2, 2, c);
                    if (lit) cv.Px(wx, wy + 2, c, 0.25f);
                }
            if (R.Chance(0.45))
            {
                int tx = bx + R.Range(2, Math.Max(3, bw - 8));
                var tank = C3.Hex("#3A2E66");
                cv.Rect(tx, top - 5, 6, 4, tank); cv.Rect(tx + 1, top - 1, 1, 1, tank); cv.Rect(tx + 4, top - 1, 1, 1, tank);
            }
            if (R.Chance(0.4) && bw > 18)
            {
                int fx = bx + bw - 8;
                var iron = C3.Hex("#120C2A");
                for (int fy = top + 8; fy < horizon - 12; fy += 10)
                {
                    bool odd = (fy / 10) % 2 == 1;
                    cv.Rect(fx, fy, 7, 1, iron);
                    cv.Px(fx + (odd ? 0 : 6), fy + 1, iron);
                    for (int s = 1; s < 9; s++) cv.Px(fx + (odd ? s : 6 - s * 6 / 8), fy + 1 + s, iron);
                }
            }
            bx += bw + R.Range(1, 4);
        }

        // --- frente de calle: ladrillos, vidrieras con toldo y carteles de neón con texto ---
        int shopH = (int)(H * 0.17), frontTop = horizon - shopH;
        string[] words = { "BAR", "HOTEL", "24H", "CLUB", "PIZZA", "ARCADE", "SUSHI", "DINER" };
        string[] neons = { "#FF3CA8", "#3CE0FF", "#FFD23C", "#7CFF6B", "#C05CFF", "#FF6A3C" };
        string[] glows = { "#FFCF7A", "#FFE9B8", "#9FF0FF" };
        string[] awnings = { "#C8243C", "#2A7FC8", "#2E9E5A" };
        bx = -R.Range(0, 8);
        int wi = R.Range(0, words.Length);
        while (bx < W)
        {
            int bw = R.Range(Math.Max(30, W / 9), Math.Max(44, W / 5));
            var brick = C3.Hex("#3A2238"); var mortar = C3.Hex("#2A1828");
            cv.Rect(bx, frontTop, bw, shopH, brick);
            for (int by = frontTop; by < horizon; by += 3)
            {
                cv.Rect(bx, by, bw, 1, mortar);
                int off = (by / 3) % 2 == 1 ? 0 : 3;
                for (int x = bx + off; x < bx + bw; x += 6) { cv.Px(x, by + 1, mortar); cv.Px(x, by + 2, mortar); }
            }
            cv.Rect(bx, frontTop, bw, 2, C3.Hex("#4C2E48"));

            int sw = Math.Max(10, bw / 2), sx = bx + 3, sy = horizon - Math.Max(8, shopH / 2);
            var glow = C3.Hex(glows[R.Range(0, 3)]);
            cv.Rect(sx - 1, sy - 1, sw + 2, horizon - sy + 1, C3.Hex("#1A1020"));
            cv.Rect(sx, sy, sw, horizon - sy, glow, 0.85f);
            for (int ly = sy + 1; ly < horizon; ly += 2) cv.Rect(sx, ly, sw, 1, C3.Hex("#1A1020"), 0.35f);
            var aw = C3.Hex(awnings[R.Range(0, 3)]);
            for (int a = 0; a < sw + 4; a++) cv.Rect(sx - 2 + a, sy - 4, 1, 3, (a / 2) % 2 == 0 ? aw : C3.Hex("#F2E8DA"));
            int dx = bx + bw - 9;
            cv.Rect(dx, horizon - 9, 6, 9, C3.Hex("#120A18")); cv.Px(dx + 4, horizon - 5, C3.Hex("#FFD23C"));

            string word = words[wi % words.Length]; wi++;
            int tw = word.Length * 4 + 3, tx2 = bx + (bw - tw) / 2, ty = frontTop - 11;
            var col = C3.Hex(neons[R.Range(0, neons.Length)]);
            cv.Rect(tx2 - 2, ty - 2, tw + 4, 11, col, 0.18f);
            cv.Rect(tx2 - 1, ty - 1, tw + 2, 9, C3.Hex("#0D0815"));
            cv.Rect(tx2 - 1, ty - 1, tw + 2, 1, col); cv.Rect(tx2 - 1, ty + 7, tw + 2, 1, col);
            cv.Rect(tx2 - 1, ty - 1, 1, 9, col); cv.Rect(tx2 + tw, ty - 1, 1, 9, col);
            cv.Text(word, tx2 + 2, ty + 1, col);
            cv.Rect(tx2 + 2, ty + 8, 1, 3, C3.Hex("#6A5A7A")); cv.Rect(tx2 + tw - 3, ty + 8, 1, 3, C3.Hex("#6A5A7A"));
            bx += bw + R.Range(2, 6);
        }

        // --- vereda y cordón ---
        cv.Rect(0, horizon, W, sideH, C3.Hex("#3B3350"));
        for (int tx = 0; tx < W; tx += 8) cv.Rect(tx, horizon, 1, sideH, C3.Hex("#2C2640"));
        cv.Rect(0, horizon + sideH / 2, W, 1, C3.Hex("#2C2640"));
        cv.Rect(0, roadY - 1, W, 1, C3.Hex("#7A6E98"));

        // --- calle mojada con textura, carril y reflejos de neón ---
        cv.Rect(0, roadY, W, H - roadY, C3.Hex("#14101F"));
        for (int yy = roadY; yy < H; yy++)
            for (int xx = (yy * 7) % 11; xx < W; xx += 11) cv.Px(xx, yy, C3.Hex("#1C1730"));
        int lane = roadY + (H - roadY) / 2;
        for (int lx = 2; lx < W; lx += 16) cv.Rect(lx, lane, 8, 1, C3.Hex("#CFC6A0"));
        for (int i = 0; i < W / 26; i++)
        {
            int rx = R.Range(0, W);
            var col = C3.Hex(neons[R.Range(0, neons.Length)]);
            for (int yy = roadY + 2; yy < H - 1; yy++)
                if (((yy + rx) & 1) == 0) cv.Px(rx, yy, col, 0.35f * (1f - (yy - roadY) / (float)(H - roadY)));
        }

        // --- faroles con cono de luz tramado ---
        var pole = C3.Hex("#4A4266"); var lamp = C3.Hex("#FFF0B8");
        for (int fx = W / 10; fx < W; fx += Math.Max(30, W / 5))
        {
            int poleTop = horizon - (int)(H * 0.20);
            cv.Rect(fx, poleTop, 1, horizon - poleTop + sideH / 2, pole);
            cv.Rect(fx, poleTop, 5, 1, pole); cv.Rect(fx + 3, poleTop + 1, 3, 2, lamp);
            for (int yy = poleTop + 3; yy < roadY + 3; yy++)
            {
                int spread = (yy - poleTop) / 3;
                for (int xx = fx + 4 - spread; xx < fx + 5 + spread; xx++)
                    if (((xx + yy) & 1) == 0) cv.Px(xx, yy, lamp, 0.12f);
            }
        }

        // --- auto estacionado ---
        int carX = (int)(W * 0.62), carY = roadY + 1;
        var car = C3.Hex("#2A2A3E");
        cv.Rect(carX, carY + 2, 26, 5, car); cv.Rect(carX + 6, carY - 1, 13, 4, car);
        cv.Rect(carX + 7, carY, 5, 2, C3.Hex("#7FB8E0"), 0.7f); cv.Rect(carX + 13, carY, 5, 2, C3.Hex("#7FB8E0"), 0.7f);
        cv.Rect(carX + 3, carY + 7, 4, 2, C3.Hex("#0A0A12")); cv.Rect(carX + 19, carY + 7, 4, 2, C3.Hex("#0A0A12"));
        cv.Rect(carX, carY + 3, 1, 2, C3.Hex("#FF2E4D")); cv.Rect(carX + 25, carY + 3, 1, 2, C3.Hex("#FFF2C4"));

        // --- tachos de basura y boca de incendio ---
        foreach (int tbx in new[] { (int)(W * 0.18), (int)(W * 0.47) })
        {
            cv.Rect(tbx, horizon - 5, 4, 5, C3.Hex("#5A5A70")); cv.Rect(tbx - 1, horizon - 6, 6, 1, C3.Hex("#6E6E88"));
        }
        int hx = (int)(W * 0.33);
        cv.Rect(hx, horizon - 4, 3, 4, C3.Hex("#C8243C")); cv.Px(hx + 1, horizon - 5, C3.Hex("#C8243C"));
        return cv;
    }
}
