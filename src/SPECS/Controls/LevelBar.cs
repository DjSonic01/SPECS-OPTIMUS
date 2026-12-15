using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Specs.Controls;

/// <summary>Barra de nivel (vertical u horizontal), lisa o segmentada tipo LED.</summary>
public sealed class LevelBar : ChartBase
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(LevelBar),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(LevelBar),
        new FrameworkPropertyMetadata(100.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(LevelBar),
        new FrameworkPropertyMetadata(Brushes.DodgerBlue, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty OrientationProperty = DependencyProperty.Register(nameof(Orientation), typeof(Orientation), typeof(LevelBar),
        new FrameworkPropertyMetadata(Orientation.Vertical, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty SegmentsProperty = DependencyProperty.Register(nameof(Segments), typeof(int), typeof(LevelBar),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public Brush Fill { get => (Brush)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public Orientation Orientation { get => (Orientation)GetValue(OrientationProperty); set => SetValue(OrientationProperty, value); }
    /// <summary>0 = barra lisa; &gt;0 = cantidad de segmentos LED.</summary>
    public int Segments { get => (int)GetValue(SegmentsProperty); set => SetValue(SegmentsProperty, value); }

    protected override void Render(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 2 || h < 2) return;
        double frac = Math.Clamp(Safe(Value) / Math.Max(1e-9, Safe(Maximum, 100)), 0, 1);
        bool vert = Orientation == Orientation.Vertical;
        var track = WithAlpha(TrackBrush, 120);

        double gap = 2;
        double len = vert ? h : w;
        // Cantidad de segmentos que realmente entran (mínimo 3 px cada uno). Antes, con una columna angosta,
        // el ancho de cada segmento daba negativo y se producía el error «Width y Height no pueden ser negativos».
        int n = Math.Min(Segments, (int)((len + gap) / (3 + gap)));

        if (Segments <= 0 || n < 3)
        {
            double r = Math.Min(vert ? w : h, 6) / 2;
            dc.DrawRoundedRectangle(track, null, R(0, 0, w, h), r, r);
            var filled = vert ? R(0, h * (1 - frac), w, h * frac) : R(0, 0, w * frac, h);
            if (frac > 0.005) dc.DrawRoundedRectangle(Fill, null, filled, r, r);
            return;
        }

        double seg = (len - gap * (n - 1)) / n;
        int lit = (int)Math.Round(frac * n);
        var dim = WithAlpha(Fill, 45);
        for (int i = 0; i < n; i++)
        {
            bool on = i < lit;
            // los últimos segmentos encendidos se tiñen de advertencia/crítico, como un vúmetro
            Brush b = on ? (i >= n * 0.9 ? (TryFindResource("SevCriticalBrush") as Brush ?? Fill)
                          : i >= n * 0.75 ? (TryFindResource("SevWarningBrush") as Brush ?? Fill) : Fill) : dim;
            var rect = vert ? R(0, h - (i + 1) * seg - i * gap, w, seg) : R(i * (seg + gap), 0, seg, h);
            dc.DrawRectangle(b, null, rect);
        }
    }
}
