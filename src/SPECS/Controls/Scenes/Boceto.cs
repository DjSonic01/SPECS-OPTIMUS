using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Specs.Controls;

/// <summary>Utilidades comunes de las escenas pasadas desde los bocetos (mismos nombres y mismo resultado).</summary>
internal static class Boceto
{
    public const double TAU = Math.PI * 2;

    public static double Clamp(double v, double a, double b) => v < a ? a : v > b ? b : v;
    public static double Lerp(double a, double b, double k) => a + (b - a) * k;
    public static double Sm(double k) { k = Clamp(k, 0, 1); return k * k * (3 - 2 * k); }

    /// <summary>Mulberry32: la misma secuencia que el boceto, de ahí sale la composición.</summary>
    internal sealed class Rng(uint seed)
    {
        private uint _s = seed;
        public double Next()
        {
            unchecked
            {
                _s += 0x6D2B79F5;
                uint t = (_s ^ (_s >> 15)) * (1 | _s);
                t = (t + (t ^ (t >> 7)) * (61 | t)) ^ t;
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }
        public double Next(double a, double b) => a + Next() * (b - a);
    }

    /// <summary>Puntos sueltos x, y, x, y…</summary>
    public static void Path(Lienzo c, ReadOnlySpan<double> p, bool close = true)
    {
        c.beginPath();
        c.moveTo(p[0], p[1]);
        for (int i = 2; i < p.Length; i += 2) c.lineTo(p[i], p[i + 1]);
        if (close) c.closePath();
    }

    public static void Poly(Lienzo c, ReadOnlySpan<double> p, Estilo f) { Path(c, p); c.fillStyle = f; c.fill(); }

    public static void Line(Lienzo c, ReadOnlySpan<double> p, Estilo col, double lw)
    {
        Path(c, p, false);
        c.strokeStyle = col; c.lineWidth = lw; c.stroke();
    }

    public static void Oval(Lienzo c, double x, double y, double rx, double ry, Estilo f, double rot = 0)
    {
        c.beginPath(); c.ellipse(x, y, Math.Max(.1, rx), Math.Max(.1, ry), rot, 0, TAU); c.fillStyle = f; c.fill();
    }

    public static void Rect(Lienzo c, double x, double y, double w, double h, Estilo f) { c.fillStyle = f; c.fillRect(x, y, w, h); }

    /// <summary>Degradado vertical con las paradas repartidas parejo.</summary>
    public static Degradado Vg(Lienzo c, double y0, double y1, params string[] stops) => Stops(c.createLinearGradient(0, y0, 0, y1), stops);

    /// <summary>Degradado horizontal con las paradas repartidas parejo.</summary>
    public static Degradado Hg(Lienzo c, double x0, double x1, params string[] stops) => Stops(c.createLinearGradient(x0, 0, x1, 0), stops);

    private static Degradado Stops(Degradado g, string[] stops)
    {
        for (int i = 0; i < stops.Length; i++) g.addColorStop(i / (stops.Length - 1.0), stops[i]);
        return g;
    }

    // Un degradado radial grande cuesta varios milisegundos por cuadro sin placa de video: el halo se calcula una vez
    // como imagen chica (con su transparencia ya puesta) y después solo se estira.
    private const int HaloSize = 128, HaloLevels = 64;
    private static readonly Dictionary<(Color, int, bool), BitmapSource> Halos = new();

    /// <summary>Brillo radial de radio <paramref name="r"/>. Por defecto, con la caída de los bocetos (1, 0,42 al 35 %, 0);
    /// con <paramref name="linear"/>, pareja del centro al borde.</summary>
    public static void Glow(Lienzo c, double x, double y, double r, Color rgb, double a, bool linear = false)
    {
        if (a <= .003 || r <= 0) return;
        int level = Math.Clamp((int)(a * HaloLevels + .5), 1, HaloLevels);
        if (!Halos.TryGetValue((rgb, level, linear), out var halo))
            Halos[(rgb, level, linear)] = halo = Halo(rgb, level / (double)HaloLevels, linear);
        c.drawImage(halo, x - r, y - r, r * 2, r * 2);
    }

    private static BitmapSource Halo(Color rgb, double a, bool linear)
    {
        var px = new byte[HaloSize * HaloSize * 4];
        const double mid = HaloSize / 2.0;
        for (int j = 0; j < HaloSize; j++)
            for (int i = 0; i < HaloSize; i++)
            {
                double d = Math.Sqrt((i + .5 - mid) * (i + .5 - mid) + (j + .5 - mid) * (j + .5 - mid)) / mid;
                if (d >= 1) continue;
                double k = a * (linear ? 1 - d : d < .35 ? Lerp(1, .42, d / .35) : Lerp(.42, 0, (d - .35) / .65));
                int o = (j * HaloSize + i) * 4;
                px[o] = (byte)(rgb.B * k + .5);   // color premultiplicado (Pbgra32)
                px[o + 1] = (byte)(rgb.G * k + .5);
                px[o + 2] = (byte)(rgb.R * k + .5);
                px[o + 3] = (byte)(255 * k + .5);
            }
        var b = BitmapSource.Create(HaloSize, HaloSize, 96, 96, PixelFormats.Pbgra32, null, px, HaloSize * 4);
        b.Freeze();
        return b;
    }
}
