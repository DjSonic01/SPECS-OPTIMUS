using System.Collections;
using System.Windows;
using System.Windows.Media;

namespace Specs.Controls;

/// <summary>Porción de un gráfico de dona. ColorKey es una clave de recurso de tema (p. ej. "Chart1Brush").</summary>
public sealed class ChartSlice
{
    public string Label { get; init; } = "";
    public double Value { get; init; }
    public string ColorKey { get; init; } = "AccentBrush";
    public string ValueText { get; init; } = "";
    public Brush? Brush => Application.Current?.TryFindResource(ColorKey) as Brush;
}

/// <summary>Gráfico de dona con texto central.</summary>
public sealed class DonutChart : ChartBase
{
    public static readonly DependencyProperty ItemsProperty = DependencyProperty.Register(
        nameof(Items), typeof(IEnumerable), typeof(DonutChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnCollectionPropertyChanged));

    public static readonly DependencyProperty CenterTextProperty = DependencyProperty.Register(
        nameof(CenterText), typeof(string), typeof(DonutChart),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CenterCaptionProperty = DependencyProperty.Register(
        nameof(CenterCaption), typeof(string), typeof(DonutChart),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ThicknessProperty = DependencyProperty.Register(
        nameof(Thickness), typeof(double), typeof(DonutChart),
        new FrameworkPropertyMetadata(16.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public IEnumerable? Items { get => (IEnumerable?)GetValue(ItemsProperty); set => SetValue(ItemsProperty, value); }
    public string CenterText { get => (string)GetValue(CenterTextProperty); set => SetValue(CenterTextProperty, value); }
    public string CenterCaption { get => (string)GetValue(CenterCaptionProperty); set => SetValue(CenterCaptionProperty, value); }
    public double Thickness { get => (double)GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }

    protected override void Render(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight, size = Math.Min(w, h);
        if (size < 20) return;
        var c = new Point(w / 2, h / 2);
        double th = Math.Min(Thickness, size / 3), r = size / 2 - th / 2 - 1;
        if (r < 2) return;

        dc.DrawEllipse(null, new Pen(TrackBrush, th), c, r, r);

        var slices = Enumerate(Items).OfType<ChartSlice>().Where(s => s.Value > 0 && !double.IsNaN(s.Value) && !double.IsInfinity(s.Value)).ToList();
        double total = slices.Sum(s => s.Value);
        if (total > 0)
        {
            double angle = -90;
            const double gap = 1.2;
            foreach (var s in slices)
            {
                double sweep = 360 * s.Value / total;
                double drawn = slices.Count > 1 ? Math.Max(0.5, sweep - gap) : Math.Min(sweep, 359.99);
                var pen = new Pen(s.Brush ?? Brushes.SteelBlue, th) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
                dc.DrawGeometry(null, pen, ArcGeo(c, r, angle, drawn));
                angle += sweep;
            }
        }

        if (!string.IsNullOrEmpty(CenterText))
            DrawCentered(dc, CenterText, Math.Max(10, size * 0.16), Foreground, new Point(c.X, c.Y - (string.IsNullOrEmpty(CenterCaption) ? 0 : size * 0.06)), true);
        if (!string.IsNullOrEmpty(CenterCaption))
            DrawCentered(dc, CenterCaption, Math.Max(9, size * 0.075), DimForeground, new Point(c.X, c.Y + size * 0.1));
    }

    private static Geometry ArcGeo(Point c, double r, double startDeg, double sweepDeg)
    {
        double a0 = startDeg * Math.PI / 180, a1 = (startDeg + sweepDeg) * Math.PI / 180;
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(new Point(c.X + r * Math.Cos(a0), c.Y + r * Math.Sin(a0)), false, false);
            ctx.ArcTo(new Point(c.X + r * Math.Cos(a1), c.Y + r * Math.Sin(a1)), new Size(r, r), 0,
                      sweepDeg > 180, SweepDirection.Clockwise, true, false);
        }
        g.Freeze();
        return g;
    }
}
