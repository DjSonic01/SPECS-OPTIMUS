using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Specs.Controls;

/// <summary>
/// Placa discreta detrás de los textos que caen directo sobre el dibujo de una skin. Los estilos fijan
/// <c>Plate.Brush="{DynamicResource PlateBrush}"</c> (null en los temas sin dibujo) y la placa solo se pone si el
/// elemento no está sobre una tarjeta o un panel. Sirve para TextBlock y Border.
/// </summary>
public static class Plate
{
    public static readonly DependencyProperty BrushProperty = DependencyProperty.RegisterAttached(
        "Brush", typeof(Brush), typeof(Plate), new PropertyMetadata(null, OnBrushChanged));
    public static void SetBrush(DependencyObject o, Brush? v) => o.SetValue(BrushProperty, v);
    public static Brush? GetBrush(DependencyObject o) => (Brush?)o.GetValue(BrushProperty);

    /// <summary>Marca el contenedor que está apoyado directo sobre el dibujo (la zona de las páginas).</summary>
    public static readonly DependencyProperty IsBackdropProperty = DependencyProperty.RegisterAttached(
        "IsBackdrop", typeof(bool), typeof(Plate), new PropertyMetadata(false));
    public static void SetIsBackdrop(DependencyObject o, bool v) => o.SetValue(IsBackdropProperty, v);
    public static bool GetIsBackdrop(DependencyObject o) => (bool)o.GetValue(IsBackdropProperty);

    // null = sin placa; si no, qué alineaciones cambió la placa (para devolverlas)
    private static readonly DependencyProperty AppliedProperty = DependencyProperty.RegisterAttached(
        "Applied", typeof(Tuple<bool, bool>), typeof(Plate), new PropertyMetadata(null));

    private static void OnBrushChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not (TextBlock or Border)) return;
        var el = (FrameworkElement)d;
        el.Loaded -= OnLoaded; el.Loaded += OnLoaded;
        el.SizeChanged -= OnSize; el.SizeChanged += OnSize;
        Apply(el);
    }

    private static void OnLoaded(object sender, RoutedEventArgs e) => Apply((FrameworkElement)sender);
    private static void OnSize(object sender, SizeChangedEventArgs e) => Round((FrameworkElement)sender);

    private static void Apply(FrameworkElement el)
    {
        var brush = GetBrush(el);
        var (back, pad) = el is TextBlock
            ? (TextBlock.BackgroundProperty, TextBlock.PaddingProperty)
            : (Border.BackgroundProperty, Border.PaddingProperty);
        var applied = (Tuple<bool, bool>?)el.GetValue(AppliedProperty);
        if (brush is not null && OnBackdrop(el))
        {
            applied ??= Tuple.Create(el.HorizontalAlignment == HorizontalAlignment.Stretch, el.VerticalAlignment == VerticalAlignment.Stretch);
            el.SetValue(AppliedProperty, applied);
            el.SetValue(back, brush);
            el.SetValue(pad, new Thickness(8, 3, 8, 3));
            if (applied.Item1) el.HorizontalAlignment = HorizontalAlignment.Left;
            if (applied.Item2) el.VerticalAlignment = VerticalAlignment.Top;
            Round(el);
        }
        else if (applied is not null)
        {
            el.ClearValue(AppliedProperty);
            el.ClearValue(back);
            el.ClearValue(pad);
            if (applied.Item1) el.ClearValue(FrameworkElement.HorizontalAlignmentProperty);
            if (applied.Item2) el.ClearValue(FrameworkElement.VerticalAlignmentProperty);
            el.ClearValue(UIElement.ClipProperty);
        }
    }

    /// <summary>Esquinas: el TextBlock no las tiene, así que se recorta.</summary>
    private static void Round(FrameworkElement el)
    {
        if (el.GetValue(AppliedProperty) is null) return;
        double r = el.TryFindResource("CardCorner") is CornerRadius c ? Math.Min(c.TopLeft, 8) : 0;
        if (el is Border b) b.CornerRadius = new CornerRadius(r);
        else if (el.ActualWidth <= 16) el.Clip = Geometry.Empty;   // sin texto solo queda el margen de la placa: no se dibuja
        else el.Clip = new RectangleGeometry(new Rect(0, 0, el.ActualWidth, el.ActualHeight), r, r);
    }

    private static bool OnBackdrop(DependencyObject o)
    {
        for (var p = VisualTreeHelper.GetParent(o); p is not null; p = VisualTreeHelper.GetParent(p))
        {
            if (GetIsBackdrop(p)) return true;
            var b = p switch { Border x => x.Background, Panel x => x.Background, _ => null };
            if (b is not null && b is not SolidColorBrush { Color.A: 0 }) return false;
        }
        return false;
    }
}
