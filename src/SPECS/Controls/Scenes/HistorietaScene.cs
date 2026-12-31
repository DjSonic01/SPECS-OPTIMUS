using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Specs.Core;
using static Specs.Controls.Boceto;

namespace Specs.Controls;

/// <summary>
/// Base de las skins de historieta: una página ilustrada (Assets/Img) sobre la que se mueven viñetas, onomatopeyas y globos
/// con los datos de la PC. Cada escena da su imagen y trabaja en los puntos de su página, sea cual sea el tamaño del archivo.
/// </summary>
internal abstract class HistorietaScene(string file, double pageWidth, double pageHeight, string shoutFont, string talkFont) : ILoadScene
{
    protected readonly Calcos Calcos = new();
    protected SceneLoad Load = SceneLoad.Empty;
    /// <summary>Escala de la ventana y de la página, y dónde empieza la página.</summary>
    protected double S, K, Ox, Oy;
    /// <summary>Tinta de los contornos.</summary>
    protected string Ink = "#15110f";
    /// <summary>Qué parte de lo que sobra se recorta arriba (0‥1).</summary>
    protected double Anchor = .75;

    private static readonly Dictionary<string, BitmapSource> Files = new();
    private ImageSource? _page;
    private int _pageWidth;

    /// <summary>Explosión con onomatopeya: puntas, colores, tamaño de letra y caja.</summary>
    protected sealed record Burst(double[] Star, string Outer, string Inner, string Text, double Size, double W, double H);

    public void SetLoad(in SceneLoad load) => Load = load;

    /// <summary>La página ya achicada (o agrandada) al tamaño con que se ve: suavizar el archivo entero en cada cuadro cuesta
    /// caro sin placa de video. Lienzo.drawImage no suaviza (píxel art); el grupo de adentro lo pide.</summary>
    private ImageSource Page(double dpi)
    {
        int pw = (int)Math.Clamp(Math.Ceiling(pageWidth * K * dpi), 64, 4096), ph = (int)Math.Ceiling(pw * pageHeight / pageWidth);
        if (_page is not null && _pageWidth == pw) return _page;
        if (!Files.TryGetValue(file, out var source))
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri("pack://application:,,,/Assets/Img/" + file);
            bitmap.EndInit();
            bitmap.Freeze();
            Files[file] = source = bitmap;
        }
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        using (var dc = visual.RenderOpen()) dc.DrawImage(source, new Rect(0, 0, pw, ph));
        var target = new RenderTargetBitmap(pw, ph, 96, 96, PixelFormats.Pbgra32);
        target.Render(visual);
        target.Freeze();
        var group = new DrawingGroup();
        RenderOptions.SetBitmapScalingMode(group, BitmapScalingMode.Linear);
        group.Children.Add(new ImageDrawing(target, new Rect(0, 0, pageWidth, pageHeight)));
        var image = new DrawingImage(group);
        image.Freeze();
        _pageWidth = pw;
        return _page = image;
    }

    /// <summary>La página llena la ventana y arranca donde termina el menú; lo que sobra, se recorta.</summary>
    public virtual void Resize(double w, double h)
    {
        Calcos.Clear();
        S = h / 768;
        double x0 = Math.Min(200 * S, w * .16);
        K = Math.Max((w - x0) / pageWidth, h / pageHeight);
        Ox = Math.Min(w - pageWidth * K, x0);
        Oy = (h - pageHeight * K) * Anchor;
    }

    public virtual void Still(Lienzo c, double w, double h)
    {
        var page = Page(c.Dpi);
        c.drawImage(page, Ox, Oy, pageWidth * K, pageHeight * K);
        if (Ox > 0) c.drawImage(page, Ox - pageWidth * K, Oy, pageWidth * K, pageHeight * K);   // detrás del menú sigue la página
    }

    public abstract void Draw(Lienzo c, double w, double h, double t);

    /// <summary>Entra en las coordenadas de la página.</summary>
    protected void EnPagina(Lienzo c) { c.save(); c.translate(Ox, Oy); c.scale(K, K); }

    /// <summary>Limita el dibujo a una viñeta (puntos x, y…).</summary>
    protected static void Recortar(Lienzo c, double[] panel) { Path(c, panel); c.clip(); }

    /// <summary>Vuelve a dibujar una viñeta corrida y agrandada alrededor de (x, y), sin salirse de su marco.</summary>
    protected void Mover(Lienzo c, double[] panel, double dx, double dy, double z, double x, double y)
    {
        c.save();
        Recortar(c, panel);
        c.translate(x + dx, y + dy); c.scale(z, z);
        c.drawImage(Page(c.Dpi), -x, -y, pageWidth, pageHeight);
        c.restore();
    }

    /// <summary>Un recorte de la página (en sus puntos) puesto en otro lugar: la foto de un diario, por ejemplo.</summary>
    protected void Recorte(Lienzo c, double sx, double sy, double sw, double x, double y, double w, double h)
    {
        double z = w / sw;
        c.save(); c.beginPath(); c.rect(x, y, w, h); c.clip();
        c.drawImage(Page(c.Dpi), x - sx * z, y - sy * z, pageWidth * z, pageHeight * z);
        c.restore();
    }

    /// <summary>Un renglón centrado. La letra se achica según el texto entero, para que no cambie mientras se escribe.</summary>
    protected static void Renglon(Lienzo c, string shown, string whole, string font, double size, double max, double x, double y, Estilo color)
    {
        if (font == "Ranchers") { shown = shown.Replace(" ", "  "); whole = whole.Replace(" ", "  "); }   // su espacio es muy angosto
        c.textAlign = "center"; c.textBaseline = "middle"; c.fillStyle = color;
        c.font = Fuente(font, size);
        double width = c.measureText(whole);
        if (width > max) c.font = Fuente(font, size * max / width);
        c.fillText(shown, x, y);
    }

    /// <summary>Renglones de un globo que se escriben letra por letra. <paramref name="big"/> es el que lleva el dato.</summary>
    protected void Globo(Lienzo c, string[] lines, double seconds, int big, double size, double max, double x, double y, string color, string accent)
    {
        int left = (int)(seconds * 24);
        double step = size * 1.16;
        for (int i = 0; i < lines.Length; i++)
        {
            string shown = lines[i][..Math.Clamp(left, 0, lines[i].Length)];
            left -= lines[i].Length;
            if (shown.Length > 0)
                Renglon(c, shown, lines[i], i == big ? shoutFont : talkFont, size * (i == big ? 1.45 : 1), max, x, y + (i - (lines.Length - 1) / 2.0) * step, i == big ? accent : color);
        }
    }

    protected static string Fuente(string font, double size) => FormattableString.Invariant($"{(font == "Comic Neue" ? "700 " : "")}{size}px {font}");

    protected static double[] Star(int n, double a, double b, uint seed)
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

    protected void Explotar(Lienzo c, double x, double y, double z, double rot, Burst o, string text)
    {
        if (z <= .01) return;
        c.save(); c.translate(x, y); c.rotate(rot); c.scale(z, z);
        Calcos.Draw(c, text, o.W, o.H, o.W / 2, o.H / 2, Math.Max(K, S) * 1.1, q =>
        {
            q.save(); q.translate(6, 8); Poly(q, o.Star, Ink); q.restore();
            Poly(q, o.Star, o.Outer); q.strokeStyle = Ink; q.lineWidth = 5; q.lineJoin = "round"; q.stroke();
            q.save(); q.scale(.76, .76); Poly(q, o.Star, o.Inner); q.lineWidth = 3.5; q.stroke(); q.restore();
            q.rotate(-.06);
            Letras(q, text, o.Size, o.Text, o.W * .72);
        });
        c.restore();
    }

    /// <summary>Onomatopeya suelta: se guarda como imagen a 60 px y se escala.</summary>
    protected void Grito(Lienzo c, string text, double x, double y, double size, string color, double rot)
    {
        if (size < 1) return;
        c.save(); c.translate(x, y); c.rotate(rot); c.scale(size / 60, size / 60);
        c.font = Fuente(shoutFont, 60);
        double bw = Math.Ceiling(c.measureText(text)) + 64;
        Calcos.Draw(c, text + color, bw, 110, bw / 2, 55, K * Math.Max(.9, size / 60), q => Letras(q, text, 60, color));
        c.restore();
    }

    /// <summary>Letras de historieta: inclinadas, con borde y sombra. Si no entran en <paramref name="max"/>, se achican.</summary>
    protected virtual void Letras(Lienzo c, string text, double size, string color, double max = double.MaxValue)
    {
        c.save(); c.transform(1, 0, -.12, 1, 0, 0);
        c.font = Fuente(shoutFont, size);
        double width = c.measureText(text);
        if (width > max) { size *= max / width; c.font = Fuente(shoutFont, size); }
        c.textAlign = "center"; c.textBaseline = "middle"; c.lineJoin = "round"; c.fillStyle = Ink; c.strokeStyle = Ink; c.lineWidth = size * .2;
        c.strokeText(text, size * .06, size * .08); c.fillText(text, size * .06, size * .08);
        c.strokeText(text, 0, 0); c.fillStyle = color; c.fillText(text, 0, 0);
        c.restore();
    }

    protected static int Entero(double v) => (int)Math.Floor(v + .5);
}
