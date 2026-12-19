using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Specs.Controls;

/// <summary>Medidor circular (arco de 270°) con valor animado y texto central.</summary>
public sealed class RadialGauge : ChartBase
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(RadialGauge),
        new FrameworkPropertyMetadata(0.0, OnValueChanged));

    private static readonly DependencyProperty DisplayValueProperty = DependencyProperty.Register(
        "DisplayValue", typeof(double), typeof(RadialGauge),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum), typeof(double), typeof(RadialGauge),
        new FrameworkPropertyMetadata(100.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ValueTextProperty = DependencyProperty.Register(
        nameof(ValueText), typeof(string), typeof(RadialGauge),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CaptionProperty = DependencyProperty.Register(
        nameof(Caption), typeof(string), typeof(RadialGauge),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(RadialGauge),
        new FrameworkPropertyMetadata(Brushes.DodgerBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ThicknessProperty = DependencyProperty.Register(
        nameof(Thickness), typeof(double), typeof(RadialGauge),
        new FrameworkPropertyMetadata(10.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShowTicksProperty = DependencyProperty.Register(
        nameof(ShowTicks), typeof(bool), typeof(RadialGauge),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SweepAngleProperty = DependencyProperty.Register(
        nameof(SweepAngle), typeof(double), typeof(RadialGauge),
        new FrameworkPropertyMetadata(270.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Ángulo del arco: 270 (medidor) o 180 (velocímetro).</summary>
    public double SweepAngle { get => (double)GetValue(SweepAngleProperty); set => SetValue(SweepAngleProperty, value); }

    public static readonly DependencyProperty ShowNeedleProperty = DependencyProperty.Register(
        nameof(ShowNeedle), typeof(bool), typeof(RadialGauge),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ValueScaleProperty = DependencyProperty.Register(
        nameof(ValueScale), typeof(double), typeof(RadialGauge), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty CaptionScaleProperty = DependencyProperty.Register(
        nameof(CaptionScale), typeof(double), typeof(RadialGauge), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));
    /// <summary>Multiplicador del tamaño del valor y de la etiqueta (tamaño de texto elegido en el widget).</summary>
    public double ValueScale { get => (double)GetValue(ValueScaleProperty); set => SetValue(ValueScaleProperty, value); }
    public double CaptionScale { get => (double)GetValue(CaptionScaleProperty); set => SetValue(CaptionScaleProperty, value); }

    /// <summary>Dibuja una aguja (estilo velocímetro).</summary>
    public bool ShowNeedle { get => (bool)GetValue(ShowNeedleProperty); set => SetValue(ShowNeedleProperty, value); }

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public string ValueText { get => (string)GetValue(ValueTextProperty); set => SetValue(ValueTextProperty, value); }
    public string Caption { get => (string)GetValue(CaptionProperty); set => SetValue(CaptionProperty, value); }
    public Brush Stroke { get => (Brush)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    public double Thickness { get => (double)GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }
    public bool ShowTicks { get => (bool)GetValue(ShowTicksProperty); set => SetValue(ShowTicksProperty, value); }

    public RadialGauge() => SetResourceReference(StrokeProperty, "AccentBrush");

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var g = (RadialGauge)d;
        double target = (double)e.NewValue;
        if (double.IsNaN(target) || double.IsInfinity(target)) target = 0;   // un sensor puede devolver NaN
        var anim = new DoubleAnimation(target, TimeSpan.FromMilliseconds(550))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        g.BeginAnimation(DisplayValueProperty, anim);
    }

    private double Sweep => SweepAngle;
    private double Start => 90 + (360 - SweepAngle) / 2;

    protected override void Render(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        double size = Math.Min(w, h);
        if (size < 20) return;

        double th = Thickness;
        double r = size / 2 - th / 2 - 2;
        bool half = SweepAngle <= 200;
        var c = half ? new Point(w / 2, h * 0.78) : new Point(w / 2, h / 2 + size * 0.04);
        if (half) { size = Math.Min(w, h * 1.6); r = Math.Min(w / 2, h * 0.72) - th / 2 - 2; }

        var trackPen = new Pen(TrackBrush, th) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawGeometry(null, trackPen, Arc(c, r, Start, Sweep));

        if (r < 2) return;
        double frac = Math.Clamp(Safe((double)GetValue(DisplayValueProperty)) / Math.Max(1e-9, Safe(Maximum, 100)), 0, 1);
        if (frac > 0.002)
        {
            // halo suave + arco principal
            var glow = new Pen(WithAlpha(Stroke, 50), th + 6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.DrawGeometry(null, glow, Arc(c, r, Start, Sweep * frac));
            var pen = new Pen(Stroke, th) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.DrawGeometry(null, pen, Arc(c, r, Start, Sweep * frac));
        }

        if (ShowTicks && size > 90)
        {
            var tickPen = new Pen(DimForeground, 1) { };
            for (int i = 0; i <= 10; i++)
            {
                double a = (Start + Sweep * i / 10) * Math.PI / 180;
                double r1 = r - th / 2 - 4, r2 = r1 - (i % 5 == 0 ? 6 : 3);
                dc.DrawLine(tickPen, new Point(c.X + r1 * Math.Cos(a), c.Y + r1 * Math.Sin(a)),
                                     new Point(c.X + r2 * Math.Cos(a), c.Y + r2 * Math.Sin(a)));
            }
        }

        if (ShowNeedle)
        {
            double fracN = Math.Clamp(Safe((double)GetValue(DisplayValueProperty)) / Math.Max(1e-9, Safe(Maximum, 100)), 0, 1);
            double an = (Start + Sweep * fracN) * Math.PI / 180;
            var tip = new Point(c.X + (r - th) * Math.Cos(an), c.Y + (r - th) * Math.Sin(an));
            dc.DrawLine(new Pen(Foreground, 2.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, c, tip);
            dc.DrawEllipse(Stroke, null, c, 4, 4);
        }

        if (half)
        {
            string vh = string.IsNullOrEmpty(ValueText) ? $"{(double)GetValue(DisplayValueProperty):0}" : ValueText;
            DrawCentered(dc, vh, Math.Max(10, size * 0.14) * Sc(ValueScale), Foreground, new Point(c.X, c.Y + size * 0.1), bold: true);
            if (!string.IsNullOrEmpty(Caption))
                DrawCentered(dc, Caption, Math.Max(8, size * 0.07) * Sc(CaptionScale), DimForeground, new Point(c.X, c.Y - r * 0.38));
            return;
        }

        string vt = string.IsNullOrEmpty(ValueText) ? $"{(double)GetValue(DisplayValueProperty):0}" : ValueText;
        DrawCentered(dc, vt, Math.Max(11, size * 0.19) * Sc(ValueScale), Foreground, new Point(c.X, c.Y - size * 0.02), bold: true);
        if (!string.IsNullOrEmpty(Caption))
            DrawCentered(dc, Caption, Math.Max(9, size * 0.085) * Sc(CaptionScale), DimForeground, new Point(c.X, c.Y + r * 0.78));
    }

    private static double Sc(double v) => double.IsNaN(v) || v <= 0 ? 1 : Math.Clamp(v, 0.3, 4);

    private static Geometry Arc(Point c, double r, double startDeg, double sweepDeg)
    {
        r = Math.Max(0.5, r);
        sweepDeg = Math.Min(sweepDeg, 359.99);
        double a0 = startDeg * Math.PI / 180, a1 = (startDeg + sweepDeg) * Math.PI / 180;
        var p0 = new Point(c.X + r * Math.Cos(a0), c.Y + r * Math.Sin(a0));
        var p1 = new Point(c.X + r * Math.Cos(a1), c.Y + r * Math.Sin(a1));
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(p0, false, false);
            ctx.ArcTo(p1, new Size(r, r), 0, sweepDeg > 180, SweepDirection.Clockwise, true, false);
        }
        g.Freeze();
        return g;
    }
}
