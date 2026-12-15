using System.Windows;
using System.Windows.Media;

namespace Specs.Controls;

/// <summary>Tiny realtime line chart. Redraws when Version changes.</summary>
public sealed class Sparkline : FrameworkElement
{
    public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(
        nameof(Values), typeof(IReadOnlyList<double>), typeof(Sparkline),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty VersionProperty = DependencyProperty.Register(
        nameof(Version), typeof(int), typeof(Sparkline),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MaxValueProperty = DependencyProperty.Register(
        nameof(MaxValue), typeof(double), typeof(Sparkline),
        new FrameworkPropertyMetadata(100.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(Sparkline),
        new FrameworkPropertyMetadata(Brushes.DodgerBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<double>? Values { get => (IReadOnlyList<double>?)GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }
    public int Version { get => (int)GetValue(VersionProperty); set => SetValue(VersionProperty, value); }
    public double MaxValue { get => (double)GetValue(MaxValueProperty); set => SetValue(MaxValueProperty, value); }
    public Brush Stroke { get => (Brush)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        try { RenderSpark(dc); } catch (Exception ex) { Specs.Core.Log.Warn($"Sparkline: {ex.Message}"); }
    }

    private void RenderSpark(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 4 || h < 4) return;

        // subtle baseline grid
        var gridPen = new Pen(new SolidColorBrush(Color.FromArgb(28, 255, 255, 255)), 1);
        gridPen.Freeze();
        for (int i = 1; i <= 3; i++)
        {
            double y = h * i / 4;
            dc.DrawLine(gridPen, new Point(0, y), new Point(w, y));
        }

        var values = Values;
        if (values is null || values.Count < 2) return;
        double max = Math.Max(1e-6, MaxValue);

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            Point P(int i)
            {
                double x = w * i / (values.Count - 1);
                double y = h - Math.Clamp(values[i] / max, 0, 1) * (h - 2) - 1;
                return new Point(x, y);
            }
            ctx.BeginFigure(new Point(0, h), true, false);
            ctx.LineTo(P(0), false, false);
            for (int i = 1; i < values.Count; i++) ctx.LineTo(P(i), true, true);
            ctx.LineTo(new Point(w, h), false, false);
        }
        geometry.Freeze();

        Brush fill;
        if (Stroke is SolidColorBrush scb)
        {
            var c = scb.Color;
            fill = new LinearGradientBrush(
                Color.FromArgb(70, c.R, c.G, c.B), Color.FromArgb(4, c.R, c.G, c.B), 90);
        }
        else fill = new SolidColorBrush(Color.FromArgb(40, 100, 150, 255));
        if (fill.CanFreeze) fill.Freeze();

        var pen = new Pen(Stroke, 1.6) { LineJoin = PenLineJoin.Round };
        pen.Freeze();
        dc.DrawGeometry(fill, pen, geometry);
    }
}
