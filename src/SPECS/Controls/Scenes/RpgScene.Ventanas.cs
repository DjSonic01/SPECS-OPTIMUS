using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Specs.Controls;

internal sealed partial class RpgScene
{
    // Cada texto se pinta una sola vez como imagen: pintar las letras en todos los cuadros cuesta demasiado sin placa de video.
    private readonly Dictionary<(string Text, string Font, Color Color), (BitmapSource Image, double Width)> _texts = new();
    private readonly Lienzo _ink = new();

    /// <summary>Texto con sombra, centrado en vertical en <paramref name="y"/>; <paramref name="max"/> achica las
    /// traducciones largas.</summary>
    private void Write(Lienzo c, double unit, string v, double x, double y, Color color, string font, string align,
        double max = double.PositiveInfinity)
    {
        double dpi = c.Dpi;
        if (!_texts.TryGetValue((v, font, color), out var t))
        {
            if (_texts.Count > 300) _texts.Clear();
            _texts[(v, font, color)] = t = Render(dpi, unit, v, color, font, max * unit);
        }
        double left = x * unit - (align == "center" ? t.Width / 2 : align == "right" ? t.Width : 0) - unit;
        double top = y * unit - t.Image.PixelHeight / dpi / 2;
        c.drawImage(t.Image, Math.Floor(left * dpi + .5) / dpi, Math.Floor(top * dpi + .5) / dpi,
            t.Image.PixelWidth / dpi, t.Image.PixelHeight / dpi);
    }

    /// <summary>El texto en un mapa de bits a la resolución de la pantalla, con un margen de un píxel de arte.</summary>
    private (BitmapSource, double) Render(double dpi, double unit, string v, Color color, string font, double max)
    {
        var visual = new DrawingVisual();
        double width;
        int wide, high;
        using (var dc = visual.RenderOpen())
        using (var c = _ink.Begin(dc))
        {
            c.font = font;
            c.textBaseline = "middle";
            width = Math.Min(c.measureText(v), max);
            wide = (int)Math.Ceiling((width + 3 * unit) * dpi);
            high = (int)Math.Ceiling(24 * unit * dpi);   // alcanza para la letra más grande, con sus acentos
            double mid = high / dpi / 2;
            c.fillStyle = Shadow;
            c.fillText(v, 1.8 * unit, mid + .8 * unit, max);
            c.fillStyle = color;
            c.fillText(v, unit, mid, max);
        }
        var image = new RenderTargetBitmap(Math.Max(1, wide), Math.Max(1, high), 96 * dpi, 96 * dpi, PixelFormats.Pbgra32);
        image.Render(visual);
        image.Freeze();
        return (image, width);
    }

    /// <summary>
    /// Ventanas azules de menú, pintadas en píxeles de pantalla sobre un mapa de bits propio: son decenas de
    /// rectángulos, que de a uno cuestan mucho sin placa de video. Se vuelven a pintar solo cuando cambia un dato.
    /// Las coordenadas son de píxel de arte y pueden tener decimales.
    /// </summary>
    private sealed class Layer
    {
        private readonly int _x, _y, _w, _h, _scale;
        private readonly uint[] _px;
        private readonly WriteableBitmap _bitmap;

        public Layer(int x, int y, int w, int h, int scale)
        {
            _x = x; _y = y; _w = w; _h = h; _scale = scale;
            _px = new uint[w * scale * h * scale];
            _bitmap = new WriteableBitmap(w * scale, h * scale, 96, 96, PixelFormats.Pbgra32, null);
        }

        public void Box(double x, double y, double w, double h, Color color)
        {
            int wide = _w * _scale, high = _h * _scale;
            int x0 = Math.Max(0, Floor((x - _x) * _scale + .5)), x1 = Math.Min(wide, Floor((x + w - _x) * _scale + .5));
            int y0 = Math.Max(0, Floor((y - _y) * _scale + .5)), y1 = Math.Min(high, Floor((y + h - _y) * _scale + .5));
            if (x1 <= x0) return;
            uint v = 0xFF000000u | (uint)color.R << 16 | (uint)color.G << 8 | color.B;
            for (int j = y0; j < y1; j++) Array.Fill(_px, v, j * wide + x0, x1 - x0);
        }

        /// <summary>Ventana azul de menú.</summary>
        public void Panel(int x, int y, int w, int h)
        {
            Box(x + 1, y, w - 2, h, Edge);
            Box(x, y + 1, w, h - 2, Edge);
            Box(x + 2, y + 1, w - 4, h - 2, Frame);
            Box(x + 1, y + 2, w - 2, h - 4, Frame);
            Box(x + 2, y + h - 2, w - 4, 1, FrameShade);
            Box(x + w - 2, y + 2, 1, h - 4, FrameShade);
            for (int i = 0; i < 8; i++) Box(x + 3, y + 3 + (h - 6) * i / 8.0, w - 6, (h - 6) / 8.0 + .4, Stripes[i]);
        }

        public void Commit() => _bitmap.WritePixels(new Int32Rect(0, 0, _w * _scale, _h * _scale), _px, _w * _scale * 4, 0);

        public void Show(Lienzo c, double unit) => c.drawImage(_bitmap, _x * unit, _y * unit, _w * unit, _h * unit);
    }
}
