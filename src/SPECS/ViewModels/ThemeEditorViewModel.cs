using System.Collections.ObjectModel;
using System.Windows.Media;
using Specs.Core;
using Specs.Services;

namespace Specs.ViewModels;

/// <summary>Un color editable del tema personalizado.</summary>
public sealed class ColorField : ObservableObject
{
    private readonly Func<string> _get;
    private readonly Action<string> _set;
    private readonly Action _changed;
    public ColorField(string label, Func<string> get, Action<string> set, Action changed) { Label = label; _get = get; _set = set; _changed = changed; }
    public string Label { get; }
    public string Hex
    {
        get => _get();
        set
        {
            var v = (value ?? "").Trim();
            if (!v.StartsWith('#')) v = "#" + v;
            try { ColorConverter.ConvertFromString(v); } catch { return; }
            _set(v.ToUpperInvariant()); OnPropertyChanged(); OnPropertyChanged(nameof(Brush)); _changed();
        }
    }
    public Brush Brush { get { try { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(Hex)); } catch { return Brushes.Transparent; } } }
    public RelayCommand PickCommand => new(() =>
    {
        var c = (Brush as SolidColorBrush)?.Color ?? Colors.Gray;
        using var d = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(c.R, c.G, c.B) };
        if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            Hex = c.A < 255 ? $"#{c.A:X2}{d.Color.R:X2}{d.Color.G:X2}{d.Color.B:X2}" : $"#{d.Color.R:X2}{d.Color.G:X2}{d.Color.B:X2}";
    });
}

/// <summary>Editor del tema «Personalizado»: colores, esquinas e imagen de fondo propia.</summary>
public sealed class ThemeEditorViewModel : ObservableObject
{
    private readonly SettingsViewModel _owner;

    public ThemeEditorViewModel(SettingsViewModel owner)
    {
        _owner = owner;
        var s = AppSettings.Current;
        void Changed() => _owner.CustomChanged(false);
        Colors.Add(new ColorField("Fondo", () => s.CustomBg, v => s.CustomBg = v, Changed));
        Colors.Add(new ColorField("Menú y barras", () => s.CustomPanel, v => s.CustomPanel = v, Changed));
        Colors.Add(new ColorField("Tarjetas", () => s.CustomCard, v => s.CustomCard = v, Changed));
        Colors.Add(new ColorField("Bordes y líneas", () => s.CustomLine, v => s.CustomLine = v, Changed));
        Colors.Add(new ColorField("Texto", () => s.CustomText, v => s.CustomText = v, Changed));
        Colors.Add(new ColorField("Texto secundario", () => s.CustomTextDim, v => s.CustomTextDim = v, Changed));
        Colors.Add(new ColorField("Acento", () => s.CustomAccent, v => s.CustomAccent = v, Changed));
        foreach (var c in Colors) c.PropertyChanged += (_, _) => AppSettings.Current.Save();
        BrowseImageCommand = new RelayCommand(BrowseImage);
        ClearImageCommand = new RelayCommand(() => { AppSettings.Current.CustomImage = ""; AppSettings.Current.Save(); OnPropertyChanged(nameof(ImageText)); _owner.CustomChanged(false); });
        ApplyCommand = new RelayCommand(() => _owner.CustomChanged(true));
        CopyCurrentCommand = new RelayCommand(CopyCurrent);
    }

    public ObservableCollection<ColorField> Colors { get; } = new();

    public double Corner
    {
        get => AppSettings.Current.CustomCorner;
        set { AppSettings.Current.CustomCorner = Math.Round(Math.Clamp(value, 0, 24)); AppSettings.Current.Save(); OnPropertyChanged(); _owner.CustomChanged(false); }
    }

    public double ImageOpacity
    {
        get => AppSettings.Current.CustomImageOpacity;
        set { AppSettings.Current.CustomImageOpacity = Math.Round(Math.Clamp(value, 0.05, 1), 2); AppSettings.Current.Save(); OnPropertyChanged(); OnPropertyChanged(nameof(ImageOpacityText)); _owner.CustomChanged(false); }
    }
    public string ImageOpacityText => $"{ImageOpacity * 100:0} %";
    public string ImageText => string.IsNullOrEmpty(AppSettings.Current.CustomImage) ? "Sin imagen" : System.IO.Path.GetFileName(AppSettings.Current.CustomImage);

    public RelayCommand BrowseImageCommand { get; }
    public RelayCommand ClearImageCommand { get; }
    public RelayCommand ApplyCommand { get; }
    public RelayCommand CopyCurrentCommand { get; }

    private void BrowseImage()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Title = "Imagen de fondo", Filter = "Imágenes|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp|Todos los archivos|*.*" };
        if (d.ShowDialog() != true) return;
        // se copia a la carpeta de SPECS para que el fondo no dependa de que el archivo original siga ahí
        try
        {
            var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SPECS");
            System.IO.Directory.CreateDirectory(dir);
            var dest = System.IO.Path.Combine(dir, "fondo" + System.IO.Path.GetExtension(d.FileName).ToLowerInvariant());
            System.IO.File.Copy(d.FileName, dest, overwrite: true);
            AppSettings.Current.CustomImage = dest;
        }
        catch (Exception ex) { Log.Warn($"Background image: {ex.Message}"); AppSettings.Current.CustomImage = d.FileName; }
        AppSettings.Current.Save();
        OnPropertyChanged(nameof(ImageText));
        _owner.CustomChanged(false);
    }

    /// <summary>Copia los colores del tema que está en uso como punto de partida.</summary>
    private void CopyCurrent()
    {
        var t = ThemeService.CurrentTheme;
        var s = AppSettings.Current;
        static string Solid(string hex) => hex.Length == 9 ? "#" + hex[3..] : hex;
        s.CustomBg = Solid(t.Bg); s.CustomPanel = t.Panel; s.CustomCard = t.Card; s.CustomLine = Solid(t.Line);
        s.CustomText = t.Text; s.CustomTextDim = t.TextDim; s.CustomCorner = t.CornerRadius;
        s.CustomAccent = ThemeService.CurrentAccent.Main;
        s.Save();
        foreach (var c in Colors) c.Hex = c.Hex;   // refresca muestras
        OnPropertyChanged(nameof(Corner));
        _owner.CustomChanged(false);
    }
}
