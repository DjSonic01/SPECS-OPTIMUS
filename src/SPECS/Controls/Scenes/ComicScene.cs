using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Specs.Core;
using static Specs.Controls.Boceto;

namespace Specs.Controls;

/// <summary>Cómic Pop: una página ilustrada (Assets/Img/comic.png) con viñetas que se mueven, onomatopeyas y globos con los
/// datos de la PC. Las posiciones son puntos de una página de 1376 × 774, sea cual sea el tamaño del archivo.</summary>
internal sealed class ComicScene : ILoadScene
{
    private const string INK = "#15110f", RE = "#e0261c", YE = "#ffd21c", DB = "#123a78", WH = "#fffaf0", PA = "#efe0bd";
    private const double IW = 1376, IH = 774;

    // viñetas que se vuelven a dibujar corridas o agrandadas: cuatro esquinas cada una
    private static readonly double[]
        Tel = [0, 4, 446, 4, 408, 236, 0, 238], Auto = [394, 252, 948, 250, 928, 432, 368, 444],
        Susto = [0, 462, 354, 458, 324, 770, 0, 770], Golpe = [368, 460, 922, 452, 890, 770, 332, 770];

    private static BitmapSource? _archivo;
    private ImageSource? _pagina;
    private int _ancho;
    private readonly Calcos _calcos = new();
    private SceneLoad _load = SceneLoad.Empty;
    private double _s, _k, _ox, _oy;

    /// <summary>Explosión con onomatopeya: puntas, colores, tamaño de letra y caja.</summary>
    private sealed record Burst(double[] Star, string F1, string F2, string F3, double Z, double W, double H);

    private static readonly Burst
        Paf = new(Star(13, 74, 118, 3), RE, YE, RE, 62, 300, 230),
        Zas = new(Star(12, 74, 116, 8), YE, RE, YE, 62, 300, 230),
        Boom = new(Star(15, 92, 136, 5), RE, WH, YE, 66, 350, 270),
        Kaboom = new(Star(14, 190, 300, 11), RE, YE, RE, 150, 760, 580);

    public void SetLoad(in SceneLoad load) => _load = load;

    /// <summary>La página ya achicada (o agrandada) al tamaño con que se ve: suavizar el archivo entero en cada cuadro cuesta
    /// caro sin placa de video. Lienzo.drawImage no suaviza (píxel art); el grupo de adentro lo pide.</summary>
    private ImageSource Pagina(double dpi)
    {
        int pw = (int)Math.Clamp(Math.Ceiling(IW * _k * dpi), 64, 4096), ph = (int)Math.Ceiling(pw * IH / IW);
        if (_pagina is not null && _ancho == pw) return _pagina;
        if (_archivo is null)
        {
            var file = new BitmapImage();
            file.BeginInit();
            file.CacheOption = BitmapCacheOption.OnLoad;
            file.UriSource = new Uri("pack://application:,,,/Assets/Img/comic.png");
            file.EndInit();
            file.Freeze();
            _archivo = file;
        }
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        using (var dc = visual.RenderOpen()) dc.DrawImage(_archivo, new Rect(0, 0, pw, ph));
        var bitmap = new RenderTargetBitmap(pw, ph, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        var group = new DrawingGroup();
        RenderOptions.SetBitmapScalingMode(group, BitmapScalingMode.Linear);
        group.Children.Add(new ImageDrawing(bitmap, new Rect(0, 0, IW, IH)));
        var image = new DrawingImage(group);
        image.Freeze();
        _ancho = pw;
        return _pagina = image;
    }

    /// <summary>La página llena la ventana y arranca donde termina el menú; lo que sobra, se recorta.</summary>
    public void Resize(double w, double h)
    {
        _calcos.Clear();
        _s = h / 768;
        double x0 = Math.Min(200 * _s, w * .16);
        _k = Math.Max((w - x0) / IW, h / IH);
        _ox = Math.Min(w - IW * _k, x0);
        _oy = (h - IH * _k) * .75;
    }

    public void Still(Lienzo c, double w, double h)
    {
        c.fillStyle = PA; c.fillRect(0, 0, w, h);
        var page = Pagina(c.Dpi);
        c.drawImage(page, _ox, _oy, IW * _k, IH * _k);
        if (_ox > 0) c.drawImage(page, _ox - IW * _k, _oy, IW * _k, IH * _k);   // detrás del menú sigue la página
    }

    public void Draw(Lienzo c, double w, double h, double t)
    {
        double u = _load.Cpu, amp = .8 + u * .32, e = t % 28 - 20, tr = Math.Sin(t * 40);
        double Beat(double o) { double q = (t * .5 + o) % 3; return q < .5 ? Math.Sin(q / .5 * Math.PI) * .16 : 0; }

        c.save(); c.translate(_ox, _oy); c.scale(_k, _k);

        bool ring = t % 3 < 1.3;
        if (ring) Mover(c, Tel, tr * 3, Math.Sin(t * 31) * 2, 1.02, 200, 130);
        Mover(c, Auto, Math.Sin(t * 17) * 1.6, Math.Sin(t * 23) * 1.4, 1.025, 660, 350);
        if (u > .6) Mover(c, Susto, tr * 2 * u, Math.Sin(t * 33) * 2 * u, 1.03, 170, 600);
        double g = t % 4 / 4, hit = g < .1 ? Sm(g / .1) : g < .5 ? 1 : 1 - Sm((g - .5) / .5);
        Mover(c, Golpe, 0, 0, 1.005 + hit * .06, 560, 640);

        if (ring) Grito(c, L.T("¡RIIING!"), 316, 34, 44 * amp, RE, -.05 + tr * .02);
        Explotar(c, 1158, 92, (.72 + Beat(0)) * amp, -.05, Boom, L.T("¡BOOM!"));
        Explotar(c, 1172, 338, (.8 + Beat(1)) * amp, .06, Zas, L.T("¡ZAS!"));
        Grito(c, L.T("¡ZUUUM!"), 852, 402, 40 * amp, YE, -.12);
        if (g > .07 && g < .6) Explotar(c, 846, 506, (g < .14 ? (g - .07) / .07 : 1 + .03 * tr) * .56 * amp, .1, Paf, L.T("¡PAF!"));
        if (t % 5 < 3.4 || u > .8) Grito(c, u > .8 ? L.T("¡SOCORRO!") : L.T("¡AAAH!"), 176, 736, 40 * amp * (1 + .05 * tr * u), YE, -.06);

        // lo que piensa el detective
        var (a, b) = ((int)(t / 9) % 4) switch
        {
            0 => (L.T("¿Y si limpio"), L.T("los temporales?")),
            1 => (L.T("Mmm… ¿quién usa"), L.T("tanta memoria?")),
            2 => (L.T("¿Habrá una"), L.T("versión nueva?")),
            _ => (L.T("Un reinicio"), L.T("cada tanto…")),
        };
        Renglon(c, a, a, 25, 176, 818, 69, INK);
        Renglon(c, b, b, 25, 176, 818, 99, INK);
        GloboDeElla(c, t);
        c.restore();

        if (e > 0 && e < 5)
        {
            double z = e < .35 ? Sm(e / .35) * 1.12 : e < .5 ? 1.12 - (e - .35) * .8 : e > 4.3 ? 1 - Sm((e - 4.3) / .7) : 1 + .012 * tr;
            Explotar(c, w * .62, h * .7, z * _s, -.07 + .02 * Math.Sin(t * 3), Kaboom, L.T("¡KABOOM!"));
        }
    }

    /// <summary>El globo de la morocha: el uso y la temperatura reales, escritos letra por letra.</summary>
    private void GloboDeElla(Lienzo c, double t)
    {
        double u = _load.Cpu, j = t % 12;
        int pct = (int)Math.Floor(u * 100 + .5), left = (int)(j % 6 * 24);
        string a, b, d;
        int big = 1;   // el renglón con el número
        bool alarm;
        if (j >= 6 && _load.CpuTempC is { } temp)   // sin sensor no hay turno de temperatura
        {
            a = L.T("Temperatura:"); b = $"{(int)Math.Floor(temp + .5)} °C";
            d = _load.Temp > .8 ? L.T("¡Uf, qué calor!") : _load.Temp > .5 ? L.T("Tibia…") : L.T("¡Fresquita!");
            alarm = _load.Temp > .8;
        }
        else
        {
            alarm = u > .85;
            if (alarm) { a = L.T("¡Está al"); b = L.F("{0} %!", pct); d = L.T("¡No afloja!"); }
            else if (u > .55) { a = L.T("¡Qué ritmo!"); b = L.T("Va al"); d = L.F("{0} %…", pct); big = 2; }
            else { a = L.T("Tranquila:"); b = L.T("apenas usa"); d = L.F("el {0} %", pct); big = 2; }
        }
        Linea(a, 0); Linea(b, 1); Linea(d, 2);

        void Linea(string q, int i)
        {
            string s = q[..Math.Clamp(left, 0, q.Length)];
            left -= q.Length;
            if (s.Length > 0) Renglon(c, s, q, i == big ? 32 : 22, 138, 1278, 502 + (i - 1) * 28, i != big ? INK : alarm ? RE : DB);
        }
    }

    // ---------- utilidades ----------

    /// <summary>Vuelve a dibujar una viñeta corrida y agrandada alrededor de (x, y), sin salirse de su marco.</summary>
    private void Mover(Lienzo c, double[] p, double dx, double dy, double z, double x, double y)
    {
        c.save();
        Path(c, [p[0] + 3, p[1] + 3, p[2] - 3, p[3] + 3, p[4] - 3, p[5] - 3, p[6] + 3, p[7] - 3]);
        c.clip();
        c.translate(x + dx, y + dy); c.scale(z, z);
        c.drawImage(Pagina(c.Dpi), -x, -y, IW, IH);
        c.restore();
    }

    /// <summary>Un renglón centrado. La letra se achica según el texto entero, para que no cambie mientras se escribe.</summary>
    private static void Renglon(Lienzo c, string s, string entero, double size, double max, double x, double y, string color)
    {
        c.textAlign = "center"; c.textBaseline = "middle"; c.fillStyle = color;
        c.font = Fuente(size);
        double width = c.measureText(entero);
        if (width > max) c.font = Fuente(size * max / width);
        c.fillText(s, x, y);
    }

    private static string Fuente(double size) => FormattableString.Invariant($"{size}px Bangers");

    private static double[] Star(int n, double a, double b, uint seed)
    {
        var r = new Rng(seed);
        var p = new double[n * 4];
        for (int i = 0; i < n * 2; i++)
        {
            double g = i / (double)n * Math.PI, v = i % 2 != 0 ? a * r.Next(.88, 1.08) : b * r.Next(.8, 1.15);
            p[i * 2] = Math.Cos(g) * v; p[i * 2 + 1] = Math.Sin(g) * v * .74;
        }
        return p;
    }

    private void Explotar(Lienzo c, double x, double y, double z, double rot, Burst o, string text)
    {
        if (z <= .01) return;
        c.save(); c.translate(x, y); c.rotate(rot); c.scale(z, z);
        _calcos.Draw(c, text, o.W, o.H, o.W / 2, o.H / 2, Math.Max(_k, _s) * 1.1, q =>
        {
            q.save(); q.translate(6, 8); Poly(q, o.Star, INK); q.restore();
            Poly(q, o.Star, o.F1); q.strokeStyle = INK; q.lineWidth = 5; q.lineJoin = "round"; q.stroke();
            q.save(); q.scale(.76, .76); Poly(q, o.Star, o.F2); q.lineWidth = 3.5; q.stroke(); q.restore();
            q.rotate(-.06);
            Letras(q, text, o.Z, o.F3, o.W * .72);
        });
        c.restore();
    }

    /// <summary>Onomatopeya suelta: se guarda como imagen a 60 px y se escala.</summary>
    private void Grito(Lienzo c, string v, double x, double y, double z, string f, double rot)
    {
        c.save(); c.translate(x, y); c.rotate(rot); c.scale(z / 60, z / 60);
        c.font = "60px Bangers";
        double bw = Math.Ceiling(c.measureText(v)) + 56;
        _calcos.Draw(c, v + f, bw, 96, bw / 2, 48, _k * .9, q => Letras(q, v, 60, f));
        c.restore();
    }

    /// <summary>Letras de historieta: inclinadas, con borde y sombra. Si no entran en <paramref name="max"/>, se achican.</summary>
    private static void Letras(Lienzo c, string v, double z, string f, double max = double.MaxValue)
    {
        c.save(); c.transform(1, 0, -.12, 1, 0, 0);
        c.font = Fuente(z);
        double width = c.measureText(v);
        if (width > max) { z *= max / width; c.font = Fuente(z); }
        c.textAlign = "center"; c.textBaseline = "middle"; c.lineJoin = "round"; c.fillStyle = INK; c.strokeStyle = INK; c.lineWidth = z * .2;
        c.strokeText(v, z * .06, z * .08); c.fillText(v, z * .06, z * .08);
        c.strokeText(v, 0, 0); c.fillStyle = f; c.fillText(v, 0, 0);
        c.restore();
    }
}
