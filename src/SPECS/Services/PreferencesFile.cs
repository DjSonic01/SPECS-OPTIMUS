using System.Windows;
using System.Windows.Media.Imaging;
using System.IO;
using Specs.Core;

namespace Specs.Services;

/// <summary>Copia de preferencias (.specsoptimus): exportar, leer, aplicar y la copia de seguridad previa.</summary>
public static class PreferencesFile
{
    public const string Extension = "specsoptimus";

    private static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SPECS");
    private static string Backups => Path.Combine(Root, "copias");

    public static void Export(string path)
    {
        var s = AppSettings.Current;
        byte[]? image = null;
        string ext = "";
        try
        {
            var f = new FileInfo(s.CustomImage.Length > 0 ? s.CustomImage : "-");
            if (f.Exists && f.Length <= PreferencesPortability.MaxImageBytes) { image = File.ReadAllBytes(f.FullName); ext = f.Extension; }
        }
        catch (Exception ex) { Log.Warn($"Preferences image: {ex.Message}"); }
        using var memory = new MemoryStream();
        PreferencesPortability.Write(memory, s, AppInfo.Version, image, ext);
        // una imagen muy grande podría dejar el archivo por encima de lo que después se acepta
        if (memory.Length > PreferencesPortability.MaxFileBytes)
        {
            memory.SetLength(0);
            PreferencesPortability.Write(memory, s, AppInfo.Version, null, "");
        }
        File.WriteAllBytes(path, memory.ToArray());
    }

    public static PreferencesPackage Read(string path)
    {
        if (new FileInfo(path).Length > PreferencesPortability.MaxFileBytes) throw new InvalidDataException("Archivo demasiado grande.");
        var package = PreferencesPortability.Read(File.ReadAllBytes(path));
        if (package.Image is { } image) CheckImage(image);
        return package;
    }

    /// <summary>La imagen tiene que poder abrirse y no ser desmesurada.</summary>
    private static void CheckImage(byte[] image)
    {
        try
        {
            using var header = new MemoryStream(image);
            var frame = BitmapDecoder.Create(header, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
            if (frame.PixelWidth > 16000 || frame.PixelHeight > 16000 || (long)frame.PixelWidth * frame.PixelHeight > 100_000_000)
                throw new InvalidDataException("La imagen es demasiado grande.");
            using var all = new MemoryStream(image);
            var test = new BitmapImage();
            test.BeginInit();
            test.CacheOption = BitmapCacheOption.OnLoad;
            test.DecodePixelWidth = 64;
            test.StreamSource = all;
            test.EndInit();
        }
        catch (Exception ex) when (ex is not InvalidDataException) { throw new InvalidDataException("La imagen no es válida.", ex); }
    }

    public static string? LastBackup()
    {
        try
        {
            return Directory.Exists(Backups)
                ? Directory.GetFiles(Backups, "antes-de-importar-*." + Extension).OrderDescending(StringComparer.Ordinal).FirstOrDefault()
                : null;
        }
        catch (Exception ex) { Log.Warn($"Preferences backups: {ex.Message}"); return null; }
    }

    private static void Backup()
    {
        Directory.CreateDirectory(Backups);
        Export(Path.Combine(Backups, $"antes-de-importar-{DateTime.Now:yyyyMMdd-HHmmss-fff}.{Extension}"));
        foreach (var old in Directory.GetFiles(Backups, "antes-de-importar-*." + Extension).OrderDescending(StringComparer.Ordinal).Skip(10))
            try { File.Delete(old); } catch { /* queda una copia vieja de más */ }
    }

    /// <summary>
    /// Aplica y guarda. Después ya no se vuelve a guardar en esta ejecución: al cerrarse, las ventanas abiertas
    /// pisarían lo importado con lo que tenían. Hay que reiniciar el programa.
    /// </summary>
    public static void Apply(PreferencesPackage package, bool backup)
    {
        if (backup) Backup();   // si no se puede guardar la copia, no se importa nada
        var s = AppSettings.Current;
        PreferencesPortability.Apply(s, package, exact: !backup);

        if (package.Image is { } image)
        {
            Directory.CreateDirectory(Root);
            var file = Path.Combine(Root, $"fondo-importado-{DateTime.Now:yyyyMMddHHmmss}{package.ImageExtension}");
            File.WriteAllBytes(file, image);
            foreach (var old in Directory.GetFiles(Root, "fondo-importado-*"))
                if (old != file) try { File.Delete(old); } catch { /* queda la imagen anterior, sin usar */ }
            s.CustomImage = file;
        }
        else s.CustomImage = "";

        // Widgets que quedaron fuera de las pantallas de este equipo.
        var screens = System.Windows.Forms.Screen.AllScreens.OrderByDescending(x => x.Primary).ToList();
        double scale = screens.Count > 0 && SystemParameters.PrimaryScreenWidth > 0 ? screens[0].Bounds.Width / SystemParameters.PrimaryScreenWidth : 1;
        var areas = screens.Select(x => (x.WorkingArea.X / scale, x.WorkingArea.Y / scale, x.WorkingArea.Width / scale, x.WorkingArea.Height / scale)).ToList();
        foreach (var w in s.ExtraWidgets.Cast<IWidgetConfig>().Prepend(s))
            (w.WidgetLeft, w.WidgetTop) = PreferencesPortability.Inside(w.WidgetLeft, w.WidgetTop, areas);

        s.SaveNow();
        AppSettings.ReadOnly = true;
    }
}
