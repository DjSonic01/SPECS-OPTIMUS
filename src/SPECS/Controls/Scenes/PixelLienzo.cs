using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Specs.Controls;

/// <summary>
/// Búfer de píxel art con índices de paleta (0 = transparente). Sirve de capa precalculada y de cuadro:
/// el color sale de la paleta recién en <see cref="Present"/>, así que cambiar la paleta anima agua y luces.
/// </summary>
internal sealed class PixelLienzo
{
    public readonly int W, H;
    public readonly byte[] P;
    /// <summary>Las capas que se desplazan dan la vuelta en horizontal: lo que sale por un borde entra por el otro.</summary>
    public bool Wrap;
    private int _top;          // primera fila con algo (se calcula al copiar la capa)
    private bool _measured;
    private uint[]? _bgra;
    private WriteableBitmap? _bitmap;

    public PixelLienzo(int w, int h, bool wrap = false) { W = w; H = h; Wrap = wrap; P = new byte[w * h]; }

    public void Px(int x, int y, byte c)
    {
        if (Wrap) { x %= W; if (x < 0) x += W; }
        else if ((uint)x >= (uint)W) return;
        if ((uint)y < (uint)H) P[y * W + x] = c;
    }

    public byte Get(int x, int y)
    {
        if (Wrap) { x %= W; if (x < 0) x += W; }
        return (uint)x < (uint)W && (uint)y < (uint)H ? P[y * W + x] : (byte)0;
    }

    public void Rect(int x, int y, int w, int h, byte c)
    {
        for (int j = Math.Max(0, y); j < Math.Min(H, y + h); j++)
            for (int i = x; i < x + w; i++) Px(i, j, c);
    }

    private static readonly byte[] Bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

    /// <summary>Tramado ordenado 4×4: verdadero en <paramref name="level"/> de cada 16 píxeles.</summary>
    public static bool Dither(int x, int y, double level) => Bayer[(y & 3) * 4 + (x & 3)] < level * 16;

    public void Shade(int x, int y, int w, int h, byte c, double level)
    {
        for (int j = y; j < y + h; j++)
            for (int i = x; i < x + w; i++)
                if (Dither(i, j, level)) Px(i, j, c);
    }

    public void Line(int x0, int y0, int x1, int y1, byte c)
    {
        int dx = Math.Abs(x1 - x0), dy = -Math.Abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, e = dx + dy;
        while (true)
        {
            Px(x0, y0, c);
            if (x0 == x1 && y0 == y1) break;
            int e2 = 2 * e;
            if (e2 >= dy) { e += dy; x0 += sx; }
            if (e2 <= dx) { e += dx; y0 += sy; }
        }
    }

    public void Ellipse(int cx, int cy, int rx, int ry, byte c)
    {
        for (int y = -ry; y <= ry; y++)
        {
            int half = (int)(rx * Math.Sqrt(Math.Max(0, 1 - y * y / ((ry + .5) * (ry + .5)))) + .35);
            for (int x = -half; x <= half; x++) Px(cx + x, cy + y, c);
        }
    }

    /// <summary>Polígono relleno; puntos como x0, y0, x1, y1…</summary>
    public void Poly(byte c, params int[] p)
    {
        int n = p.Length / 2, minY = int.MaxValue, maxY = int.MinValue;
        for (int i = 0; i < n; i++) { minY = Math.Min(minY, p[i * 2 + 1]); maxY = Math.Max(maxY, p[i * 2 + 1]); }
        Span<double> xs = stackalloc double[n];
        for (int y = Math.Max(0, minY); y <= Math.Min(H - 1, maxY); y++)
        {
            int count = 0;
            double sy = Math.Min(y + .5, maxY - .01);
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                double xi = p[i * 2], yi = p[i * 2 + 1], xj = p[j * 2], yj = p[j * 2 + 1];
                if ((yi <= sy) != (yj <= sy)) xs[count++] = xi + (sy - yi) / (yj - yi) * (xj - xi);
            }
            xs[..count].Sort();
            for (int i = 0; i + 1 < count; i += 2)
                for (int x = (int)Math.Floor(xs[i] + .5); x < (int)Math.Floor(xs[i + 1] + .5); x++) Px(x, y, c);
        }
    }

    /// <summary>Sprite dibujado con texto: cada letra de <paramref name="keys"/> usa el color del mismo lugar; el resto no pinta.</summary>
    public void Sprite(int x, int y, string[] rows, string keys, ReadOnlySpan<byte> colors, bool flip = false)
    {
        for (int j = 0; j < rows.Length; j++)
            for (int i = 0; i < rows[j].Length; i++)
            {
                int k = keys.IndexOf(rows[j][flip ? rows[j].Length - 1 - i : i]);
                if (k >= 0) Px(x + i, y + j, colors[k]);
            }
    }

    /// <summary>Copia otra superficie (sin los transparentes) en (x, y).</summary>
    public void Draw(PixelLienzo s, int x, int y)
    {
        for (int j = Math.Max(0, -y); j < s.H && y + j < H; j++)
            for (int i = Math.Max(0, -x); i < s.W && x + i < W; i++)
            {
                byte c = s.P[j * s.W + i];
                if (c != 0) P[(y + j) * W + x + i] = c;
            }
    }

    /// <summary>Copia una capa que da la vuelta, corrida <paramref name="offset"/> píxeles hacia la izquierda.</summary>
    public void Scroll(PixelLienzo layer, int offset)
    {
        if (!layer._measured)
        {
            int i = Array.FindIndex(layer.P, b => b != 0);
            layer._top = i < 0 ? layer.H : i / layer.W;
            layer._measured = true;
        }
        offset %= layer.W;
        if (offset < 0) offset += layer.W;
        for (int y = layer._top; y < Math.Min(H, layer.H); y++)
        {
            int row = y * layer.W, sx = offset, o = y * W;
            for (int x = 0; x < W; x++)
            {
                byte c = layer.P[row + sx];
                if (c != 0) P[o + x] = c;
                if (++sx == layer.W) sx = 0;
            }
        }
    }

    /// <summary>Pasa el búfer por la paleta a un mapa de bits reutilizado y lo dibuja ampliado <paramref name="scale"/> veces.</summary>
    public void Present(Lienzo c, uint[] palette, int scale)
    {
        _bgra ??= new uint[W * H];
        for (int i = 0; i < P.Length; i++) _bgra[i] = palette[P[i]];
        Blit(c, scale);
    }

    /// <summary>Como la otra, con mapa de luces: <paramref name="lut"/> tiene 256 colores por nivel y
    /// <paramref name="light"/> dice el nivel de cada píxel.</summary>
    public void Present(Lienzo c, uint[] lut, byte[] light, int scale)
    {
        _bgra ??= new uint[W * H];
        for (int i = 0; i < P.Length; i++) _bgra[i] = lut[light[i] << 8 | P[i]];
        Blit(c, scale);
    }

    private void Blit(Lienzo c, int scale)
    {
        _bitmap ??= new WriteableBitmap(W, H, 96, 96, PixelFormats.Bgr32, null);
        _bitmap.WritePixels(new Int32Rect(0, 0, W, H), _bgra!, W * 4, 0);
        c.drawImage(_bitmap, 0, 0, W * scale / c.Dpi, H * scale / c.Dpi);
    }

    public static uint Rgb(string hex) => 0xFF000000 | Convert.ToUInt32(hex.TrimStart('#'), 16);

    public static uint Mix(uint a, uint b, double k)
    {
        uint Ch(int s) => (uint)(((a >> s) & 255) + (((int)((b >> s) & 255) - (int)((a >> s) & 255)) * k)) << s;
        return 0xFF000000 | Ch(16) | Ch(8) | Ch(0);
    }
}

/// <summary>Azar repetible (xorshift32): la composición sale igual en cada arranque.</summary>
internal struct PixelRng
{
    private uint _x;
    public PixelRng(uint seed) => _x = seed * 2654435761u | 1;
    public int Next(int from, int to)
    {
        _x ^= _x << 13; _x ^= _x >> 17; _x ^= _x << 5;
        return from + (int)(_x % (uint)Math.Max(1, to - from));
    }
}
