using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Specs.Controls;

/// <summary>Miniatura de una skin con escena (clave de decoración → cuadro fijo). Null si no es una escena.</summary>
public sealed class SceneThumb : IValueConverter
{
    private static readonly Dictionary<string, BitmapSource?> Cache = new();

    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not string key) return null;
        if (Cache.TryGetValue(key, out var done)) return done;
        try { return Cache[key] = Render(key); }
        catch (Exception ex) { Specs.Core.Log.Warn($"Miniatura {key}: {ex.Message}"); return Cache[key] = null; }
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;

    // La escena se dibuja como en una ventana de 1280×720 y se guarda reducida a 384×216.
    private static BitmapSource? Render(string key)
    {
        var scene = SceneCatalog.Create(key);
        if (scene is null) return null;
        const double w = 1280, h = 720, k = 0.3;
        scene.Resize(w, h);
        (scene as ILoadScene)?.SetLoad(SceneLoad.Example);
        var lienzo = new Lienzo { Dpi = k };
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(k, k));
            using (lienzo.Begin(dc)) { scene.Still(lienzo, w, h); scene.Draw(lienzo, w, h, 4); }
            dc.Pop();
        }
        var rtb = new RenderTargetBitmap((int)(w * k), (int)(h * k), 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        return rtb;
    }
}

/// <summary>¿La clave de decoración corresponde a una escena animada?</summary>
public sealed class IsScene : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is string key && SceneCatalog.Scenes.ContainsKey(key);
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
