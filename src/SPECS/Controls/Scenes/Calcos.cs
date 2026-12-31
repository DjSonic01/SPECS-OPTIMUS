using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Specs.Controls;

/// <summary>
/// El «calco» de los bocetos: un dibujo que se repite se guarda como imagen transparente a la escala de la pantalla y
/// después solo se coloca bajo la transformación vigente. Vaciar en <see cref="ISkinScene.Resize"/>; si cambian los ppp
/// cambia la escala y la imagen se rehace en el mismo lugar, así que la memoria no crece.
/// </summary>
internal sealed class Calcos
{
    private sealed record Calco(ImageSource Image, double W, double H, double Z);

    private const int MaxSide = 2048;
    private readonly Dictionary<string, Calco> _items = new();
    private readonly Lienzo _lienzo = new();

    public void Clear() => _items.Clear();

    /// <summary>Coloca el dibujo <paramref name="key"/>: caja de <paramref name="w"/> × <paramref name="h"/> con el origen en
    /// (<paramref name="ox"/>, <paramref name="oy"/>). <paramref name="escala"/> es la ampliación con la que se va a ver
    /// (sin contar los ppp, que se suman acá); tiene que ser fija mientras no cambie el tamaño. Lo que solo se traslada,
    /// con escala 1, se puede copiar sin suavizar (<paramref name="suave"/> en false), que cuesta bastante menos.</summary>
    public void Draw(Lienzo c, string key, double w, double h, double ox, double oy, double escala, Action<Lienzo> paint, bool suave = true, double alpha = 1)
    {
        double z = Math.Clamp(escala * c.Dpi, .25, MaxSide / Math.Max(1, Math.Max(w, h)));
        if (!_items.TryGetValue(key, out var k) || k.Z != z) _items[key] = k = Make(w, h, ox, oy, z, paint, suave);
        c.drawImage(k.Image, -ox, -oy, k.W, k.H, alpha);
    }

    private Calco Make(double w, double h, double ox, double oy, double z, Action<Lienzo> paint, bool suave)
    {
        int pw = Math.Max(1, (int)Math.Ceiling(w * z)), ph = Math.Max(1, (int)Math.Ceiling(h * z));
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        using (_lienzo.Begin(dc))
        {
            _lienzo.scale(z, z);
            _lienzo.translate(ox, oy);
            paint(_lienzo);
        }
        var bitmap = new RenderTargetBitmap(pw, ph, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        // Lienzo.drawImage no suaviza (píxel art): el grupo de adentro pide el suavizado para este dibujo
        var group = new DrawingGroup();
        RenderOptions.SetBitmapScalingMode(group, suave ? BitmapScalingMode.Linear : BitmapScalingMode.NearestNeighbor);
        group.Children.Add(new ImageDrawing(bitmap, new Rect(0, 0, pw, ph)));
        var image = new DrawingImage(group);
        image.Freeze();
        return new Calco(image, pw / z, ph / z, z);
    }
}
