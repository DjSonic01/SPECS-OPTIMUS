using System.Collections;
using System.Windows;
using System.Windows.Media;
using Specs.Models;

namespace Specs.Controls;

/// <summary>Gráfico de radar (araña) para los sub-puntajes del sistema (0–100).</summary>
public sealed class RadarChart : ChartBase
{
    public static readonly DependencyProperty ItemsProperty = DependencyProperty.Register(
        nameof(Items), typeof(IEnumerable), typeof(RadarChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnCollectionPropertyChanged));

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(RadarChart),
        new FrameworkPropertyMetadata(Brushes.DodgerBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    public IEnumerable? Items { get => (IEnumerable?)GetValue(ItemsProperty); set => SetValue(ItemsProperty, value); }
    public Brush Stroke { get => (Brush)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

    public RadarChart() => SetResourceReference(StrokeProperty, "AccentBrush");

    protected override void Render(DrawingContext dc)
    {
        var items = Enumerate(Items).OfType<ScoreEntry>().ToList();
        double w = ActualWidth, h = ActualHeight;
        if (items.Count < 3 || w < 60 || h < 60) return;

        var c = new Point(w / 2, h / 2);
        double r = Math.Min(w, h) / 2 - 34;
        if (r < 10) return;
        int n = items.Count;
        Point At(int i, double frac)
        {
            double a = -Math.PI / 2 + 2 * Math.PI * i / n;
            return new Point(c.X + r * frac * Math.Cos(a), c.Y + r * frac * Math.Sin(a));
        }

        var gridPen = new Pen(TrackBrush, 1);
        foreach (var ring in new[] { 0.25, 0.5, 0.75, 1.0 })
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(At(0, ring), false, true);
                for (int i = 1; i < n; i++) ctx.LineTo(At(i, ring), true, false);
            }
            g.Freeze();
            dc.DrawGeometry(null, gridPen, g);
        }
        for (int i = 0; i < n; i++) dc.DrawLine(gridPen, c, At(i, 1));

        var poly = new StreamGeometry();
        using (var ctx = poly.Open())
        {
            ctx.BeginFigure(At(0, Math.Clamp(items[0].Score / 100, 0.02, 1)), true, true);
            for (int i = 1; i < n; i++) ctx.LineTo(At(i, Math.Clamp(items[i].Score / 100, 0.02, 1)), true, true);
        }
        poly.Freeze();
        dc.DrawGeometry(WithAlpha(Stroke, 60), new Pen(Stroke, 2) { LineJoin = PenLineJoin.Round }, poly);

        for (int i = 0; i < n; i++)
        {
            var p = At(i, Math.Clamp(items[i].Score / 100, 0.02, 1));
            dc.DrawEllipse(Stroke, null, p, 3.5, 3.5);

            var lp = At(i, 1.0);
            var ft = Text($"{Specs.Core.L.T(items[i].Name)}  {items[i].Score:0}", 11, Foreground, true);
            double dx = lp.X - c.X, dy = lp.Y - c.Y;
            double x = dx > 5 ? lp.X + 6 : dx < -5 ? lp.X - ft.Width - 6 : lp.X - ft.Width / 2;
            double y = dy > 5 ? lp.Y + 4 : dy < -5 ? lp.Y - ft.Height - 4 : lp.Y - ft.Height / 2;
            dc.DrawText(ft, new Point(Math.Clamp(x, 0, w - ft.Width), Math.Clamp(y, 0, h - ft.Height)));
        }
    }
}
