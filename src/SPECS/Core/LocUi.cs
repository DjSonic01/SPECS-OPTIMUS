using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;

namespace Specs.Core;

/// <summary>Traducción automática de las pantallas (ver Loc.cs).</summary>
public static partial class L
{
    // ------------------------------------------------------------ interfaz
    /// <summary>
    /// Guarda el idioma en uso donde lo lee el instalador (HKCU\Software\SPECS OPTIMUS → Language): al actualizar,
    /// el instalador propone este idioma en lugar del de Windows y no se pierde el que se eligió en Configuración.
    /// </summary>
    public static void RememberForInstaller(string code)
    {
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\SPECS OPTIMUS");
            k?.SetValue("Language", code);
        }
        catch (Exception ex) { Log.Warn($"Language registry: {ex.Message}"); }
    }

    /// <summary>Marca de cada TextBlock ya traducido: <see cref="Handled"/> o el último texto fijo que se tradujo.</summary>
    private static readonly DependencyProperty LocStateProperty =
        DependencyProperty.RegisterAttached("LocState", typeof(object), typeof(L), new PropertyMetadata(null));
    private static readonly object Handled = new();

    /// <summary>
    /// Traduce automáticamente los textos de las pantallas: los escritos en XAML, los que vienen de una propiedad
    /// (Text="{Binding …}") y el contenido de botones, menús, listas y descripciones emergentes.
    /// </summary>
    public static void HookUi(Application app)
    {
        if (Lang == "es") return;
        // Textos sueltos (botones, menús, listas, descripciones emergentes): plantilla para «string» que los traduce
        var f = new FrameworkElementFactory(typeof(TextBlock));
        f.SetBinding(TextBlock.TextProperty, new Binding { Converter = TranslateConverter.Instance });
        var dt = new DataTemplate(typeof(string)) { VisualTree = f };
        dt.Seal();
        app.Resources[new DataTemplateKey(typeof(string))] = dt;
        // Cada TextBlock se traduce la primera vez que se acomoda en pantalla. Se usa SizeChanged porque WPF lo
        // dispara en todos los elementos al ubicarlos; «Loaded» sólo llega a los que tienen un manejador propio
        // (por eso antes la mayoría de los textos de las pantallas quedaban en español).
        EventManager.RegisterClassHandler(typeof(TextBlock), FrameworkElement.SizeChangedEvent, new SizeChangedEventHandler((s, _) => OnTextBlockShown(s)), true);
        EventManager.RegisterClassHandler(typeof(TextBlock), FrameworkElement.LoadedEvent, new RoutedEventHandler((s, _) => OnTextBlockShown(s)), true);
    }

    private static void OnTextBlockShown(object sender)
    {
        if (sender is not TextBlock tb) return;
        object? state = tb.GetValue(LocStateProperty);
        if (ReferenceEquals(state, Handled)) return;
        // texto fijo ya traducido (si el programa lo cambió después, se traduce de nuevo)
        if (state is string done && tb.GetValue(TextBlock.TextProperty) is string cur && string.Equals(cur, done, StringComparison.Ordinal)) return;
        try
        {
            // Texto armado con fragmentos (Run, Bold, Hyperlink…): se traduce cada fragmento sin perder el formato.
            var inlines = LogicalTreeHelper.GetChildren(tb).OfType<Inline>().ToList();
            if (inlines.Count > 0)
            {
                foreach (var inline in inlines) TranslateInline(inline);
                tb.SetValue(LocStateProperty, Handled);
                return;
            }
            bool local = TranslateProperty(tb, TextBlock.TextProperty) == Source.Fixed;
            tb.SetValue(LocStateProperty, local ? (tb.GetValue(TextBlock.TextProperty) as string ?? "") : Handled);
        }
        catch (Exception ex) { tb.SetValue(LocStateProperty, Handled); Log.Warn($"Traducción de texto: {ex.Message}"); }
    }

    private static void TranslateInline(Inline inline)
    {
        switch (inline)
        {
            case Run r: TranslateProperty(r, Run.TextProperty); break;
            case Span s: foreach (var i in s.Inlines.ToList()) TranslateInline(i); break;
        }
    }

    private enum Source { Bound, Fixed, Other }

    /// <summary>Traduce el texto de la propiedad: si viene de un enlace, lo vuelve a enlazar con el traductor.</summary>
    private static Source TranslateProperty(DependencyObject o, DependencyProperty p)
    {
        var be = BindingOperations.GetBindingExpression(o, p);
        if (be is not null)
        {
            var b = be.ParentBinding;
            if (b.Converter is null && string.IsNullOrEmpty(b.StringFormat) && b.Mode is not (BindingMode.TwoWay or BindingMode.OneWayToSource))
                BindingOperations.SetBinding(o, p, WithTranslation(b));
            return Source.Bound;
        }
        var vs = DependencyPropertyHelper.GetValueSource(o, p);
        if (vs.IsExpression) return Source.Other;   // MultiBinding, TemplateBinding o recurso: no se toca
        if (vs.BaseValueSource is BaseValueSource.Local or BaseValueSource.ParentTemplate)
        {
            if (o.GetValue(p) is string s && s.Length > 0)
            {
                string t = T(s);
                // SetCurrentValue: no pisa los disparadores de las plantillas (siguen pudiendo cambiar el texto)
                if (!ReferenceEquals(t, s) && t != s) o.SetCurrentValue(p, t);
            }
            return Source.Fixed;
        }
        return Source.Other;   // estilo u otro origen: no se toca
    }

    private static Binding WithTranslation(Binding b)
    {
        var n = new Binding
        {
            Path = b.Path, Mode = b.Mode, UpdateSourceTrigger = b.UpdateSourceTrigger,
            FallbackValue = b.FallbackValue, TargetNullValue = b.TargetNullValue, IsAsync = b.IsAsync,
            ConverterCulture = b.ConverterCulture, BindsDirectlyToSource = b.BindsDirectlyToSource,
            NotifyOnTargetUpdated = b.NotifyOnTargetUpdated, Delay = b.Delay,
            Converter = TranslateConverter.Instance,
        };
        if (!string.IsNullOrEmpty(b.XPath)) n.XPath = b.XPath;
        if (b.Source is not null) n.Source = b.Source;
        else if (b.RelativeSource is not null) n.RelativeSource = b.RelativeSource;
        else if (!string.IsNullOrEmpty(b.ElementName)) n.ElementName = b.ElementName;
        return n;
    }
}

/// <summary>Convertidor que traduce un texto (o lo deja igual si no es texto).</summary>
public sealed class TranslateConverter : IValueConverter
{
    public static readonly TranslateConverter Instance = new();
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string s) return L.T(s);
        if (value is null) return null;
        if (targetType == typeof(string) || targetType == typeof(object))
            return value is IFormattable f ? f.ToString(null, culture) : value.ToString();
        return value;
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Cuadros de mensaje traducidos.</summary>
public static class Msg
{
    public static MessageBoxResult Show(string text, string caption = "SPECS OPTIMUS", MessageBoxButton buttons = MessageBoxButton.OK, MessageBoxImage icon = MessageBoxImage.None,
        MessageBoxResult byDefault = MessageBoxResult.None)
        => System.Windows.MessageBox.Show(L.T(text), L.T(caption), buttons, icon, byDefault);   // el cuadro de Windows (no este mismo método)
}
