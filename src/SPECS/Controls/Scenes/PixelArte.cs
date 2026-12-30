namespace Specs.Controls;

/// <summary>Color con componentes sin recortar (0..255, o multiplicadores de luz).</summary>
internal readonly record struct PixelColor(double R, double G, double B)
{
    public static PixelColor Hex(string hex)
    {
        uint v = PixelLienzo.Rgb(hex);
        return new((v >> 16) & 255, (v >> 8) & 255, v & 255);
    }

    public static PixelColor Mix(PixelColor a, PixelColor b, double k)
        => new(Boceto.Lerp(a.R, b.R, k), Boceto.Lerp(a.G, b.G, k), Boceto.Lerp(a.B, b.B, k));

    public static PixelColor operator *(PixelColor a, double k) => new(a.R * k, a.G * k, a.B * k);
    public static PixelColor operator *(PixelColor a, PixelColor b) => new(a.R * b.R, a.G * b.G, a.B * b.B);
}

/// <summary>Foco de un grupo de luces: color (multiplicador) y fuerza.</summary>
internal readonly record struct Foco(PixelColor C, double K);

/// <summary>Paleta que se arma agregando colores: cada escena guarda los índices.</summary>
internal sealed class PixelPaleta
{
    public readonly List<string> Hex = new() { "#000000" };

    public byte Add(string hex)
    {
        Hex.Add(hex);
        return (byte)(Hex.Count - 1);
    }

    public byte[] Add(params string[] ramp) => ramp.Select(Add).ToArray();

    public PixelColor[] Colores() => Hex.Select(PixelColor.Hex).ToArray();
}

/// <summary>Volumen, contornos y letras sobre <see cref="PixelLienzo"/> (lo que tiene el boceto y el lienzo no).</summary>
internal static class PixelArte
{
    /// <summary>Franja vertical tramada entre los colores de una rampa.</summary>
    public static void VRamp(this PixelLienzo q, int x, int y, int w, int h, params byte[] ramp)
    {
        int n = ramp.Length - 1;
        for (int j = 0; j < h; j++)
        {
            double v = j / (double)Math.Max(1, h - 1) * n;
            int k = Math.Min(n - 1, (int)Math.Floor(v));
            double f = v - k;
            for (int i = 0; i < w; i++) q.Px(x + i, y + j, PixelLienzo.Dither(x + i, y + j, f) ? ramp[k + 1] : ramp[k]);
        }
    }

    /// <summary>Oscurece un tono dentro de una rampa, con tramado.</summary>
    public static void Down(this PixelLienzo q, int x, int y, int w, int h, byte[] ramp, double level)
    {
        for (int j = y; j < y + h; j++)
            for (int i = x; i < x + w; i++)
            {
                int k = Array.IndexOf(ramp, q.Get(i, j));
                if (k > 0 && PixelLienzo.Dither(i, j, level)) q.Px(i, j, ramp[k - 1]);
            }
    }

    /// <summary>Tono de una rampa (de oscuro a claro) según la luz <paramref name="d"/>, con tramado entre tonos.</summary>
    public static byte Tone(int x, int y, double d, ReadOnlySpan<byte> ramp)
    {
        double v = Math.Max(0, Math.Min(.999, d)) * ramp.Length;
        int k = (int)Math.Floor(v);
        double f = v - k;
        return ramp[f > .62 && k + 1 < ramp.Length && PixelLienzo.Dither(x, y, (f - .62) * 2) ? k + 1 : k];
    }

    /// <summary>Bola con volumen; la luz viene de arriba a la izquierda.</summary>
    public static void Ball(this PixelLienzo q, double cx, double cy, double rx, double ry, ReadOnlySpan<byte> ramp)
    {
        for (int y = (int)Math.Ceiling(cy - ry); y <= cy + ry; y++)
            for (int x = (int)Math.Ceiling(cx - rx); x <= cx + rx; x++)
            {
                double nx = (x - cx) / (rx + .01), ny = (y - cy) / (ry + .01), d = nx * nx + ny * ny;
                if (d > 1) continue;
                q.Px(x, y, Tone(x, y, (nx * -.5 + ny * -.62 + Math.Sqrt(1 - d) * .6) * .52 + .42, ramp));
            }
    }

    /// <summary>Miembro con volumen: cápsula que va de un radio a otro.</summary>
    public static void Limb(this PixelLienzo q, double x0, double y0, double r0, double x1, double y1, double r1, ReadOnlySpan<byte> ramp)
    {
        double dx = x1 - x0, dy = y1 - y0, l2 = dx * dx + dy * dy, m = Math.Max(r0, r1);
        if (l2 == 0) l2 = 1;
        for (int y = (int)Math.Floor(Math.Min(y0, y1) - m); y <= Math.Max(y0, y1) + m; y++)
            for (int x = (int)Math.Floor(Math.Min(x0, x1) - m); x <= Math.Max(x0, x1) + m; x++)
            {
                double k = Math.Max(0, Math.Min(1, ((x - x0) * dx + (y - y0) * dy) / l2));
                double r = r0 + (r1 - r0) * k, ex = x - x0 - dx * k, ey = y - y0 - dy * k, d = (ex * ex + ey * ey) / (r * r + .01);
                if (d > 1) continue;
                q.Px(x, y, Tone(x, y, (ex / r * -.5 + ey / r * -.62 + Math.Sqrt(1 - d) * .6) * .52 + .42, ramp));
            }
    }

    /// <summary>Contorno: pinta los vacíos que tocan algo.</summary>
    public static PixelLienzo Outline(this PixelLienzo q, byte c)
    {
        var o = (byte[])q.P.Clone();
        int w = q.W, h = q.H;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (o[i] == 0 && ((x > 0 && o[i - 1] != 0) || (x < w - 1 && o[i + 1] != 0) || (y > 0 && o[i - w] != 0) || (y < h - 1 && o[i + w] != 0)))
                    q.P[i] = c;
            }
        return q;
    }

    /// <summary>Copia otra superficie (sin los transparentes), opcionalmente en espejo.</summary>
    public static void Draw(this PixelLienzo q, PixelLienzo s, int x, int y, bool flip)
    {
        for (int j = Math.Max(0, -y); j < s.H && y + j < q.H; j++)
            for (int i = 0; i < s.W; i++)
            {
                byte c = s.P[j * s.W + (flip ? s.W - 1 - i : i)];
                if (c != 0) q.Px(x + i, y + j, c);
            }
    }

    // letras de cartel, 5 de alto
    private static readonly Dictionary<char, string[]> Font = new (char, string)[]
    {
        ('A', "0110 1001 1111 1001 1001"), ('B', "1110 1001 1110 1001 1110"), ('C', "0111 1000 1000 1000 0111"),
        ('D', "1110 1001 1001 1001 1110"), ('E', "1111 1000 1110 1000 1111"), ('F', "1111 1000 1110 1000 1000"),
        ('G', "0111 1000 1011 1001 0111"), ('H', "1001 1001 1111 1001 1001"), ('I', "1 1 1 1 1"),
        ('K', "1001 1010 1100 1010 1001"), ('L', "1000 1000 1000 1000 1111"), ('M', "10001 11011 10101 10001 10001"),
        ('N', "1001 1101 1011 1001 1001"), ('O', "0110 1001 1001 1001 0110"), ('P', "1110 1001 1110 1000 1000"),
        ('R', "1110 1001 1110 1010 1001"), ('S', "0111 1000 0110 0001 1110"), ('T', "11111 00100 00100 00100 00100"),
        ('U', "1001 1001 1001 1001 0110"), ('V', "10001 10001 01010 01010 00100"), ('X', "1001 1001 0110 1001 1001"),
        ('Y', "10001 01010 00100 00100 00100"), ('Z', "1111 0001 0110 1000 1111"), ('2', "1110 0001 0110 1000 1111"),
        ('4', "1001 1001 1111 0001 0001"), (' ', "00 00 00 00 00"),
    }.ToDictionary(p => p.Item1, p => p.Item2.Split(' '));

    public static void Text(this PixelLienzo q, int x, int y, string v, byte c, int big = 1, bool down = false)
    {
        foreach (char ch in v)
        {
            var g = Font.TryGetValue(ch, out var found) ? found : Font[' '];
            for (int j = 0; j < g.Length; j++)
                for (int i = 0; i < g[j].Length; i++)
                    if (g[j][i] == '1') q.Rect(x + i * big, y + j * big, big, big, c);
            if (down) y += 6 * big; else x += (g[0].Length + 1) * big;
        }
    }
}

/// <summary>Luces: cada foco es de un grupo; el mapa guarda grupo y nivel (4 por grupo). 0 = luz ambiente.</summary>
internal sealed class PixelLuces
{
    public readonly int W, H;
    public readonly byte[] M;

    public PixelLuces(int w, int h) { W = w; H = h; M = new byte[w * h]; }

    public void Spot(double cx, double cy, double rx, double ry, int g, double force) => Spot(cx, cy, rx, ry, g, force, 0, 0, W, H);

    /// <summary>Foco elíptico; <paramref name="force"/> es la fuerza en el centro. Solo pinta donde es más fuerte que lo que hay.</summary>
    public void Spot(double cx, double cy, double rx, double ry, int g, double force, int x0, int y0, int x1, int y1)
    {
        for (int y = Math.Max(y0, (int)Math.Floor(cy - ry)); y < Math.Min(y1, cy + ry); y++)
            for (int x = Math.Max(x0, (int)Math.Floor(cx - rx)); x < Math.Min(x1, cx + rx); x++)
            {
                double dx = (x - cx) / rx, dy = (y - cy) / ry, v = 1 - Math.Sqrt(dx * dx + dy * dy);
                if (v <= 0) continue;
                Put(x, y, g, v * (force == 0 ? 1 : force) * 1.15);
            }
    }

    public void Put(int x, int y, int g, double f)
    {
        double v = Math.Min(.999, f) * 4.4;
        int k = (int)Math.Floor(v), lv = Math.Min(4, PixelLienzo.Dither(x, y, v - k) ? k + 1 : k), i = y * W + x;
        if (lv <= 0 || (uint)i >= (uint)M.Length) return;
        int old = M[i];
        if (old == 0 || ((old - 1) & 3) + 1 < lv) M[i] = (byte)(1 + g * 4 + lv - 1);
    }

    private static uint Pack(double r, double g, double b)
        => 0xFF000000u | (uint)Math.Clamp(r, 0, 255) << 16 | (uint)Math.Clamp(g, 0, 255) << 8 | (uint)Math.Clamp(b, 0, 255);

    /// <summary>
    /// Tabla de colores (0xFFRRGGBB): 256 por nivel de luz. <paramref name="amb"/> multiplica el ambiente y los
    /// colores marcados en <paramref name="glow"/> brillan solos.
    /// </summary>
    public static void Tabla(uint[] lut, PixelColor[] colors, PixelColor amb, ReadOnlySpan<Foco> groups, bool[] glow)
    {
        for (int i = 1; i < colors.Length; i++)
        {
            var b = colors[i];
            bool s = glow[i];
            var lit = s ? b : b * amb;
            lut[i] = Pack(lit.R, lit.G, lit.B);
            for (int g = 0; g < groups.Length; g++)
            {
                var (c, k) = groups[g];
                for (int l = 1; l < 5; l++)
                {
                    double f = k * l * .25;
                    lut[(g * 4 + l) << 8 | i] = s ? lut[i] : Pack(
                        b.R * (amb.R + c.R * f) + c.R * f * 14, b.G * (amb.G + c.G * f) + c.G * f * 14, b.B * (amb.B + c.B * f) + c.B * f * 14);
                }
            }
        }
    }
}

/// <summary>Cómo es un caminante de <see cref="Persona"/>.</summary>
internal sealed record PersonaRasgos
{
    public byte Ink, Eye, White;
    /// <summary>Rampas: piel (5 tonos), camisa y pantalón (4) y sombrero.</summary>
    public byte[] Sk = null!, Sh = null!, Pa = null!, Hc = null!;
    public bool Big, Tail, Torn, Apron;
    public int Dress, Hh, Lean, Arm, Hat, Seed;
}

/// <summary>Caminante de perfil (mira a la izquierda), 40×48, pies en y = 46. f: 0..3 paso, 4 brazos arriba.</summary>
internal static class Persona
{
    public static PixelLienzo Dibujar(PersonaRasgos o, int f)
    {
        var q = new PixelLienzo(40, 48);
        var r = new PixelRng((uint)o.Seed);
        bool big = o.Big, up = f == 4;
        const int b = 46, hx = 21;
        int hip = b - (int)Math.Floor(o.Hh * .46), sho = b - (int)Math.Floor(o.Hh * .8);
        int st = new[] { 3, 1, -3, -1 }[f % 4], w = big ? 6 : o.Dress != 0 ? 3 : 4, sx = hx - o.Lean, bob = up ? 0 : f % 2;
        byte[] sk = o.Sk, sh = o.Sh, pa = o.Pa;
        byte ink = o.Ink;

        void Leg(int dx, ReadOnlySpan<byte> c, bool far)
        {
            double kx = hx + dx * .5 - 1, fx = hx + dx;
            q.Limb(hx + (far ? 1 : -1), hip, big ? 3.2 : 2.3, kx, (hip + b) / 2.0, big ? 2.8 : 2, c);
            q.Limb(kx, (hip + b) / 2.0, big ? 2.6 : 1.9, fx, b - 2, big ? 2.2 : 1.6, c);
            q.Rect((int)Math.Floor(fx) - 3, b - 2, 5, 2, ink);
        }

        void Arm(bool far, ReadOnlySpan<byte> c, ReadOnlySpan<byte> kk)
        {
            int x = sx + (far ? 2 : -1), y = sho + 2 + bob;
            if (up)
            {
                int d = far ? 1 : -1;
                if (far && o.Arm == 1) { q.Limb(x, y, 1.9, x + 3, y + 7, 1.7, c); q.Limb(x + 3, y + 7, 1.6, x + 4, y + 13, 1.3, kk); return; }
                q.Limb(x, y, big ? 2.8 : 1.9, x + d * 7, y - 4, 1.7, c);
                q.Limb(x + d * 7, y - 4, 1.6, x + d * 10, y - 12, 1.3, kk);
                q.Px(x + d * 11, y - 14, kk[2]);
                q.Px(x + d * 9, y - 14, kk[2]);
                return;
            }
            int a = far ? (o.Arm + 1) % 3 : o.Arm;
            if (a == 0)
            {
                q.Limb(x, y, big ? 3 : 2, x - 6, y + 4, 1.8, c);
                q.Limb(x - 6, y + 4, 1.7, x - 13, y + 1 + bob, 1.4, kk);
                q.Px(x - 15, y + bob, kk[2]);
                q.Px(x - 15, y + 2 + bob, kk[2]);
            }
            else
            {
                double hand = x - a * 2 - st * .4;
                q.Limb(x, y, big ? 3 : 2, x + 1 - a, y + 7, 1.8, c);
                q.Limb(x + 1 - a, y + 7, big ? 2.2 : 1.7, hand, y + 13, 1.4, kk);
                q.Px((int)Math.Floor(hand), y + 15, kk[2]);
            }
        }

        Arm(true, sh.AsSpan(0, 2), sk.AsSpan(0, 3));
        Leg(-st, pa.AsSpan(0, 3), true);
        Leg(st, pa, false);
        if (o.Dress != 0)
        {
            int n = o.Dress;
            for (int j = 0; j < n; j++)
                for (int i = -w - j / 3; i <= w + j / 3; i++)
                    if (j < n - 2 || (i + j) % 3 != 0)
                        q.Px(hx + i, hip - 3 + j, sh[Math.Max(0, Math.Min(3, 2 - (int)Math.Floor((i + w) / 4.0) + (i % 4 == 0 ? 1 : 0)))]);
        }
        q.Limb(sx, sho + 3 + bob, w, hx, hip, w - 1, sh);
        if (big) q.Ball(sx + 1, (sho + hip) / 2.0 + 2, w + 2, 8, sh);
        if (o.Tail)
        {
            q.Poly(sh[1], hx, hip - 2, hx + 5, hip - 2, hx + 7, hip + 9, hx + 2, hip + 5);
            q.Rect(sx - 4, sho + 2 + bob, 2, 7, o.White);
            q.Px(sx - 4, sho + 3 + bob, ink);
        }
        if (o.Torn)
            for (int i = 0; i < 5; i++)
            {
                int x = sx + r.Next(-3, 5), y = r.Next(sho + 5, hip);
                q.Px(x, y, sk[1 + i % 2]);
                if (i % 2 != 0) q.Px(x + 1, y, sk[2]);
            }
        if (o.Apron)
        {
            q.Rect(sx - 4, sho + 6 + bob, 4, 14, o.White);
            q.Rect(sx - 4, sho + 6 + bob, 8, 1, o.White);
        }
        int cx = sx - 2, cy = sho - 4 + bob;
        q.Limb(sx - 1, sho + bob, 1.8, cx, cy + 1, 1.8, sk);
        q.Ball(cx, cy, big ? 4.6 : 4, big ? 5 : 4.6, sk);
        q.Rect(cx - 4, cy, 2, 2, ink);
        q.Px(cx - 4, cy, o.Eye);
        q.Rect(cx - 1, cy, 1, 2, ink);
        q.Rect(cx - 4, cy + 3, 3, 1 + o.Seed % 2, ink);
        byte[] hc = o.Hc;
        switch (o.Hat)
        {
            case 1: q.Ball(cx + 1, cy - 3, 4.4, 2.6, hc); q.Rect(cx + 3, cy - 2, 2, 4, hc[1]); break;
            case 2: q.Ball(cx + 1, cy - 3, 4.4, 2.6, hc); q.Rect(cx + 3, cy - 2, 2, 9, hc[1]); break;
            case 3: q.Ball(cx, cy - 3, 5, 3, hc); q.Rect(cx - 7, cy - 2, 10, 1, hc[0]); break;
            case 4: q.Rect(cx - 4, cy - 5, 8, 2, hc[2]); q.Rect(cx - 7, cy - 3, 5, 1, hc[1]); break;
            case 5: q.Ball(cx + 2, cy - 1, 3.6, 5, hc.AsSpan(0, 3)); q.Rect(cx + 3, cy, 3, 9, hc[1]); break;
            case 6: q.Rect(cx - 4, cy - 12, 9, 8, hc[1]); q.Rect(cx - 3, cy - 12, 3, 8, hc[2]); q.Rect(cx - 7, cy - 4, 15, 1, hc[2]); break;
            case 7: q.Rect(cx - 3, cy - 8, 8, 4, o.White); q.Ball(cx + 1, cy - 9, 5, 3, hc); break;
            case 8:
                q.Ball(cx + 1, cy - 3, 5, 3, hc);
                q.Poly(o.White, cx + 1, cy - 5, cx + 8, cy + 2, cx + 13, cy + 20, cx + 6, cy + 18, cx + 3, cy + 2);
                break;
        }
        Arm(false, sh, sk);
        return q.Outline(ink);
    }
}
