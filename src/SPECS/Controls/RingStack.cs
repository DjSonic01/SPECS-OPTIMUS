using System.Collections;
using System.Windows;
using System.Windows.Media;

namespace Specs.Controls;

/// <summary>Elemento de <see cref="RingStack"/>.</summary>
public interface IRingItem
{
    double Percent { get; }
    double GaugeMax { get; }
    Brush? ResolvedBrush { get; }
    /// <summary>false para los elementos sin porcentaje (hora, red): no llevan anillo.</summary>
    bool HasPercent { get; }
}

/// <summary>Anillos concéntricos: un arco por métrica, del exterior al interior.</summary>
public sealed class RingStack : ChartBase
{
    public static readonly DependencyProperty ItemsProperty = DependencyProperty.Register(nameof(Items), typeof(IEnumerable), typeof(RingStack),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnCollectionPropertyChanged));
    public static readonly DependencyProperty VersionProperty = DependencyProperty.Register(nameof(Version), typeof(int), typeof(RingStack),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    public IEnumerable? Items { get => (IEnumerable?)GetValue(ItemsProperty); set => SetValue(ItemsProperty, value); }
    public int Version { get => (int)GetValue(VersionProperty); set => SetValue(VersionProperty, value); }

    protected override void Render(DrawingContext dc)
    {
        var items = Enumerate(Items).OfType<IRingItem>().Where(i => i.HasPercent).ToList();
        double size = Math.Min(ActualWidth, ActualHeight);
        if (items.Count == 0 || size < 20) return;
        var c = new Point(ActualWidth / 2, ActualHeight / 2);
        double outer = size / 2 - 2;
        double th = Math.Clamp(outer / (items.Count * 1.45), 3, 12);
        for (int i = 0; i < items.Count; i++)
        {
            double r = outer - th / 2 - i * th * 1.4;
            if (r < th) break;
            dc.DrawEllipse(null, new Pen(WithAlpha(TrackBrush, 110), th), c, r, r);
            double frac = Math.Clamp(Safe(items[i].Percent) / Math.Max(1, Safe(items[i].GaugeMax, 100)), 0, 1);
            if (frac < 0.003) continue;
            var pen = new Pen(items[i].ResolvedBrush ?? Brushes.DodgerBlue, th) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.DrawGeometry(null, pen, Arc(c, r, -90, 359.9 * frac));
        }
    }

    private static Geometry Arc(Point c, double r, double start, double sweep)
    {
        double a0 = start * Math.PI / 180, a1 = (start + sweep) * Math.PI / 180;
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(new Point(c.X + r * Math.Cos(a0), c.Y + r * Math.Sin(a0)), false, false);
            ctx.ArcTo(new Point(c.X + r * Math.Cos(a1), c.Y + r * Math.Sin(a1)), new Size(r, r), 0, sweep > 180, SweepDirection.Clockwise, true, false);
        }
        g.Freeze();
        return g;
    }
}
