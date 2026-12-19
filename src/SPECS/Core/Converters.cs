using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using Specs.Models;

namespace Specs.Core;

public sealed class SeverityToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var res = Application.Current.Resources;
        return value switch
        {
            Severity.Excellent => res["SevExcellentBrush"],
            Severity.Good => res["SevGoodBrush"],
            Severity.Warning => res["SevWarningBrush"],
            Severity.Critical => res["SevCriticalBrush"],
            _ => res["TextBrush"]
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class SeverityToDimBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var res = Application.Current.Resources;
        return value switch
        {
            Severity.Excellent => res["SevExcellentBrush"],
            Severity.Good => res["SevGoodBrush"],
            Severity.Warning => res["SevWarningBrush"],
            Severity.Critical => res["SevCriticalBrush"],
            _ => res["TextDimBrush"]
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool b = value is true;
        if (Invert) b = !b;
        return b ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is null || (value is string str && str.Length == 0) ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class BoolToGridLengthConverter : IValueConverter
{
    public double TrueValue { get; set; } = 64;
    public double FalseValue { get; set; } = 236;
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => new GridLength(value is true ? TrueValue : FalseValue);
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Convierte un color hex de string (p. ej. "#3B82F6") en un pincel, para las vistas previas de temas.</summary>
public sealed class HexToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        try { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(value as string ?? "#000000")); }
        catch { return Brushes.Transparent; }
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Valor numérico → severidad (uso: alto = malo). ConverterParameter "temp" usa umbrales de temperatura.</summary>
public sealed class LoadToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        double v = value is double d ? d : 0;
        bool temp = parameter as string == "temp";
        var res = Application.Current.Resources;
        if (temp) return v >= 85 ? res["SevCriticalBrush"] : v >= 70 ? res["SevWarningBrush"] : res["AccentBrush"];
        return v >= 90 ? res["SevCriticalBrush"] : v >= 75 ? res["SevWarningBrush"] : res["AccentBrush"];
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Puntaje 0–100 → pincel de severidad (alto = bueno).</summary>
public sealed class ScoreToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        double v = value is double d ? d : 0;
        var res = Application.Current.Resources;
        return v >= 85 ? res["SevExcellentBrush"] : v >= 65 ? res["SevGoodBrush"] : v >= 40 ? res["SevWarningBrush"] : res["SevCriticalBrush"];
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Clave de recurso (p. ej. "Chart1Brush") → pincel actual del tema.</summary>
public sealed class ResourceKeyToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => (value is string key ? Application.Current.TryFindResource(key) as Brush : null) ?? Brushes.Gray;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Visible sólo cuando el número es 0 (mensajes de "lista vacía").</summary>
public sealed class ZeroToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is int i && i == 0 ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class BoolToThicknessConverter : IValueConverter
{
    public Thickness TrueValue { get; set; }
    public Thickness FalseValue { get; set; }
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is true ? TrueValue : FalseValue;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Menú compacto: sin barra de desplazamiento visible (la rueda del mouse sigue funcionando).</summary>
public sealed class BoolToScrollVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is true ? System.Windows.Controls.ScrollBarVisibility.Hidden : System.Windows.Controls.ScrollBarVisibility.Auto;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class BoolToAlignmentConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is true ? HorizontalAlignment.Center : HorizontalAlignment.Left;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>true si el valor (string) es igual al parámetro.</summary>
public sealed class EqualsToBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => Equals(value as string, parameter as string);
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Widget: muestra el mini-gráfico sólo en estilos Línea / Área / Barras y si la fila tiene serie.</summary>
public sealed class ChartRowVisibilityConverter : IMultiValueConverter
{
    public object Convert(object[] v, Type t, object p, CultureInfo c)
        => v.Length >= 2 && v[0] is true && v[1] is string s &&
           (s is "Línea" or "Área" or "Barras" ||
            // Red no tiene porcentaje: en los estilos de barra se muestra su gráfico de línea en lugar de una barra vacía
            (v.Length > 2 && v[2] is false && s is "LED" or "Barra de progreso"))
            ? Visibility.Visible : Visibility.Collapsed;
    public object[] ConvertBack(object v, Type[] t, object p, CultureInfo c) => throw new NotSupportedException();
}

/// <summary>Widget: muestra la barra de progreso sólo en el estilo «Barra de progreso».</summary>
public sealed class ProgressRowVisibilityConverter : IMultiValueConverter
{
    public object Convert(object[] v, Type t, object p, CultureInfo c)
        => v.Length == 2 && v[0] is true && v[1] as string == "Barra de progreso" ? Visibility.Visible : Visibility.Collapsed;
    public object[] ConvertBack(object v, Type[] t, object p, CultureInfo c) => throw new NotSupportedException();
}

/// <summary>Visible sólo si todos los valores son true.</summary>
public sealed class AllTrueVisibilityConverter : IMultiValueConverter
{
    public object Convert(object[] v, Type t, object p, CultureInfo c) => v.All(x => x is true) ? Visibility.Visible : Visibility.Collapsed;
    public object[] ConvertBack(object v, Type[] t, object p, CultureInfo c) => throw new NotSupportedException();
}

/// <summary>Widget: barra LED sólo para los elementos con porcentaje (la hora y la red no la llevan).</summary>
public sealed class LedRowVisibilityConverter : IMultiValueConverter
{
    public object Convert(object[] v, Type t, object p, CultureInfo c)
        => v.Length == 2 && v[0] is true && v[1] as string == "LED" ? Visibility.Visible : Visibility.Collapsed;
    public object[] ConvertBack(object v, Type[] t, object p, CultureInfo c) => throw new NotSupportedException();
}

/// <summary>Color de un gráfico del widget: el elegido por el usuario o, si es automático, según la carga.</summary>
public sealed class RowBrushConverter : IMultiValueConverter
{
    public object Convert(object[] v, Type t, object p, CultureInfo c)
    {
        if (v.Length > 0 && v[0] is Brush custom) return custom;
        double val = v.Length > 1 && v[1] is double d ? d : 0;
        bool temp = v.Length > 2 && v[2] is true;
        var res = Application.Current.Resources;
        if (v.Length > 3 && v[3] as string == "accent") return res["AccentBrush"];
        if (temp) return val >= 85 ? res["SevCriticalBrush"] : val >= 70 ? res["SevWarningBrush"] : res["AccentBrush"];
        return val >= 90 ? res["SevCriticalBrush"] : val >= 75 ? res["SevWarningBrush"] : res["AccentBrush"];
    }
    public object[] ConvertBack(object v, Type[] t, object p, CultureInfo c) => throw new NotSupportedException();
}

/// <summary>Multiplica un número por el parámetro (tamaños de fuente).</summary>
public sealed class MultiplyConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => (value is double d ? d : 1) * double.Parse(parameter as string ?? "1", CultureInfo.InvariantCulture);
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Nombre de color de la paleta del widget → pincel de muestra.</summary>
public sealed class ColorNameToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => Specs.ViewModels.WidgetViewModel.BrushFor(value as string ?? "")
           ?? (Application.Current.TryFindResource("AccentBrush") as Brush) ?? Brushes.Gray;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Nombre de fuente del catálogo → FontFamily (vista previa en los desplegables).</summary>
public sealed class FontNamePreviewConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value as string == FontCatalog.ThemeDefault
            ? (Application.Current.TryFindResource("UiFont") as FontFamily) ?? new FontFamily("Segoe UI")
            : FontCatalog.Get(value as string ?? "");
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Visible si el valor (string) coincide con el parámetro.</summary>
public sealed class EqualsToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => Equals(value as string, parameter as string) ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>"Arriba a la derecha" → alineación derecha (vista previa del contador de FPS).</summary>
public sealed class CornerToAlignmentConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value as string == "Arriba a la derecha" ? HorizontalAlignment.Right : HorizontalAlignment.Left;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
