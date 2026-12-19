using System.Collections;
using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Specs.Controls;

/// <summary>Base común para los gráficos dibujados a mano (sin dependencias externas).</summary>
public abstract class ChartBase : FrameworkElement
{
    public static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(
        nameof(Foreground), typeof(Brush), typeof(ChartBase),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty DimForegroundProperty = DependencyProperty.Register(
        nameof(DimForeground), typeof(Brush), typeof(ChartBase),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TrackBrushProperty = DependencyProperty.Register(
        nameof(TrackBrush), typeof(Brush), typeof(ChartBase),
        new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromArgb(40, 128, 128, 128)), FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }
    public Brush DimForeground { get => (Brush)GetValue(DimForegroundProperty); set => SetValue(DimForegroundProperty, value); }
    public Brush TrackBrush { get => (Brush)GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }

    protected ChartBase()
    {
        SetResourceReference(ForegroundProperty, "TextBrush");
        SetResourceReference(DimForegroundProperty, "TextDimBrush");
        SetResourceReference(TrackBrushProperty, "LineBrush");
        SnapsToDevicePixels = true;
    }

    private static readonly HashSet<string> LoggedRenderErrors = new();

    /// <summary>
    /// Todos los gráficos dibujan dentro de <see cref="Render"/>. Si algo falla (tamaños raros durante el diseño,
    /// valores inválidos de un sensor…), el error se registra una sola vez y el control simplemente no se dibuja
    /// en ese cuadro: nunca más una cascada de ventanas de error.
    /// </summary>
    protected sealed override void OnRender(DrawingContext dc)
    {
        if (ActualWidth <= 0 || ActualHeight <= 0 || double.IsNaN(ActualWidth) || double.IsNaN(ActualHeight)) return;
        try { Render(dc); }
        catch (Exception ex)
        {
            string key = GetType().Name + ex.Message;
            lock (LoggedRenderErrors)
                if (LoggedRenderErrors.Add(key)) Specs.Core.Log.Warn($"Render {GetType().Name}: {ex.Message}");
        }
    }

    protected abstract void Render(DrawingContext dc);

    /// <summary>Rectángulo seguro: nunca con ancho/alto negativos ni NaN.</summary>
    protected static Rect R(double x, double y, double w, double h)
        => new(x, y, double.IsNaN(w) || w < 0 ? 0 : w, double.IsNaN(h) || h < 0 ? 0 : h);

    protected static double Safe(double v, double fallback = 0) => double.IsNaN(v) || double.IsInfinity(v) ? fallback : v;

    protected static readonly Typeface UiFont = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    protected static readonly Typeface UiFontBold = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    protected FormattedText Text(string s, double size, Brush brush, bool bold = false)
        => new(Specs.Core.L.T(s ?? ""), CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, bold ? UiFontBold : UiFont,
               size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    protected void DrawCentered(DrawingContext dc, string s, double size, Brush brush, Point center, bool bold = false)
    {
        var ft = Text(s, size, brush, bold);
        dc.DrawText(ft, new Point(center.X - ft.Width / 2, center.Y - ft.Height / 2));
    }

    protected static Brush WithAlpha(Brush b, byte alpha)
    {
        if (b is SolidColorBrush s)
        {
            var c = s.Color;
            var r = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
            r.Freeze();
            return r;
        }
        return b;
    }

    /// <summary>Se re-dibuja cuando cambia una colección observable enlazada.</summary>
    protected static void OnCollectionPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var chart = (ChartBase)d;
        if (e.OldValue is INotifyCollectionChanged oldC) oldC.CollectionChanged -= chart.OnItemsChanged;
        if (e.NewValue is INotifyCollectionChanged newC) newC.CollectionChanged += chart.OnItemsChanged;
        chart.InvalidateVisual();
    }

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) => InvalidateVisual();

    protected static IEnumerable<object> Enumerate(IEnumerable? items)
        => items is null ? Enumerable.Empty<object>() : items.Cast<object>();
}
