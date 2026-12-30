using System.Collections;
using System.Windows;
using System.Windows.Media;

namespace Specs.Controls;

/// <summary>Serie para <see cref="LineChart"/>.</summary>
public interface IChartSeries
{
    string Name { get; }
    IReadOnlyList<double> Values { get; }
    int Count { get; }
    string ColorKey { get; }
}

/// <summary>Gráfico de líneas/áreas en tiempo real con grilla, ejes y varias series superpuestas.</summary>
public sealed class LineChart : ChartBase
{
    public static readonly DependencyProperty SeriesProperty = DependencyProperty.Register(
        nameof(Series), typeof(IEnumerable), typeof(LineChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnCollectionPropertyChanged));

    public static readonly DependencyProperty VersionProperty = DependencyProperty.Register(
        nameof(Version), typeof(int), typeof(LineChart),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MaxValueProperty = DependencyProperty.Register(
        nameof(MaxValue), typeof(double), typeof(LineChart),
        new FrameworkPropertyMetadata(100.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty AutoScaleProperty = DependencyProperty.Register(
        nameof(AutoScale), typeof(bool), typeof(LineChart),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty UnitProperty = DependencyProperty.Register(
        nameof(Unit), typeof(string), typeof(LineChart),
        new FrameworkPropertyMetadata("%", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShowAxisProperty = DependencyProperty.Register(
        nameof(ShowAxis), typeof(bool), typeof(LineChart),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FillAreaProperty = DependencyProperty.Register(
        nameof(FillArea), typeof(bool), typeof(LineChart),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeOverrideProperty = DependencyProperty.Register(
        nameof(StrokeOverride), typeof(Brush), typeof(LineChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Color fijo para todas las series (si es null se usa el color de cada serie).</summary>
    public Brush? StrokeOverride { get => (Brush?)GetValue(StrokeOverrideProperty); set => SetValue(StrokeOverrideProperty, value); }

    public static readonly DependencyProperty FillTopOpacityProperty = DependencyProperty.Register(
        nameof(FillTopOpacity), typeof(double), typeof(LineChart),
        new FrameworkPropertyMetadata(0.33, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty FillBottomOpacityProperty = DependencyProperty.Register(
        nameof(FillBottomOpacity), typeof(double), typeof(LineChart),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    /// <summary>Opacidad del relleno del modo área arriba y abajo del gráfico (el widget usa un relleno más marcado).</summary>
    public double FillTopOpacity { get => (double)GetValue(FillTopOpacityProperty); set => SetValue(FillTopOpacityProperty, value); }
    public double FillBottomOpacity { get => (double)GetValue(FillBottomOpacityProperty); set => SetValue(FillBottomOpacityProperty, value); }

    public static readonly DependencyProperty BarModeProperty = DependencyProperty.Register(
        nameof(BarMode), typeof(bool), typeof(LineChart),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShowGridProperty = DependencyProperty.Register(
        nameof(ShowGrid), typeof(bool), typeof(LineChart),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty GridBrushProperty = DependencyProperty.Register(
        nameof(GridBrush), typeof(Brush), typeof(LineChart),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BreakOnGapsProperty = DependencyProperty.Register(
        nameof(BreakOnGaps), typeof(bool), typeof(LineChart),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
    /// <summary>Sin relleno: los valores NaN dejan un hueco en la línea en lugar de dibujarse como cero.</summary>
    public bool BreakOnGaps { get => (bool)GetValue(BreakOnGapsProperty); set => SetValue(BreakOnGapsProperty, value); }

    public IEnumerable? Series { get => (IEnumerable?)GetValue(SeriesProperty); set => SetValue(SeriesProperty, value); }
    public int Version { get => (int)GetValue(VersionProperty); set => SetValue(VersionProperty, value); }
    public double MaxValue { get => (double)GetValue(MaxValueProperty); set => SetValue(MaxValueProperty, value); }
    public bool AutoScale { get => (bool)GetValue(AutoScaleProperty); set => SetValue(AutoScaleProperty, value); }
    public string Unit { get => (string)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    public bool ShowAxis { get => (bool)GetValue(ShowAxisProperty); set => SetValue(ShowAxisProperty, value); }
    public bool FillArea { get => (bool)GetValue(FillAreaProperty); set => SetValue(FillAreaProperty, value); }
    public bool BarMode { get => (bool)GetValue(BarModeProperty); set => SetValue(BarModeProperty, value); }
    public bool ShowGrid { get => (bool)GetValue(ShowGridProperty); set => SetValue(ShowGridProperty, value); }
    public Brush GridBrush { get => (Brush)GetValue(GridBrushProperty); set => SetValue(GridBrushProperty, value); }

    public LineChart() => SetResourceReference(GridBrushProperty, "GridLineBrush");

    protected override void Render(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 12 || h < 10) return;

        // Fondo transparente para que el control reciba eventos de mouse.
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));

        var series = Enumerate(Series).OfType<IChartSeries>().ToList();
        double max = MaxValue;
        if (AutoScale)
        {
            double peak = series.SelectMany(s => s.Values).Where(v => !double.IsNaN(v) && !double.IsInfinity(v)).DefaultIfEmpty(0).Max();
            max = NiceCeiling(Math.Max(peak * 1.15, 1));
        }
        max = Math.Max(Safe(max, 100), 1e-6);

        double left = ShowAxis ? 40 : 0, bottom = ShowAxis ? 16 : 0;
        if (w - left - 2 < 8 || h - bottom - 6 < 4) { left = 0; bottom = 0; }   // demasiado chico para los ejes
        if (w - left - 2 < 4 || h - bottom - 6 < 2) return;
        var plot = new Rect(left, 4, w - left - 2, h - bottom - 6);
        bool axis = left > 0;

        var gridPen = new Pen(GridBrush, 1) { DashStyle = new DashStyle(new double[] { 3, 3 }, 0) };
        for (int i = 0; i <= 4 && (ShowGrid || ShowAxis); i++)
        {
            double y = plot.Top + plot.Height * i / 4;
            dc.DrawLine(gridPen, new Point(plot.Left, y), new Point(plot.Right, y));
            if (axis)
            {
                double v = max * (4 - i) / 4;
                var ft = Text(FormatAxis(v), 10, DimForeground);
                dc.DrawText(ft, new Point(left - ft.Width - 6, y - ft.Height / 2));
            }
        }
        if (axis)
        {
            int n = series.FirstOrDefault()?.Values.Count ?? 60;
            var ftL = Text($"-{n}s", 10, DimForeground);
            dc.DrawText(ftL, new Point(plot.Left, plot.Bottom + 2));
            var ftR = Text("ahora", 10, DimForeground);
            dc.DrawText(ftR, new Point(plot.Right - ftR.Width, plot.Bottom + 2));
        }

        foreach (var s in series)
        {
            var values = s.Values;
            int count = Math.Min(s.Count, values.Count);
            if (count < 2) continue;
            var brush = StrokeOverride ?? (TryFindResource(s.ColorKey) as Brush) ?? Brushes.DodgerBlue;
            int startIdx = values.Count - count;

            if (BarMode)
            {
                // Histograma: una barra por muestra (últimas que entren en el ancho).
                int maxBars = Math.Max(4, (int)(plot.Width / 4));
                int first = Math.Max(startIdx, values.Count - maxBars);
                int n = values.Count - first;
                double bw = plot.Width / n;
                var fillB = WithAlpha(brush, 210);
                for (int i = first; i < values.Count; i++)
                {
                    double bh = Math.Clamp(Safe(values[i]) / max, 0, 1) * plot.Height;
                    if (bh < 0.5) continue;
                    dc.DrawRectangle(fillB, null, R(plot.Left + (i - first) * bw + bw * 0.15, plot.Bottom - bh, Math.Max(1, bw * 0.7), bh));
                }
                continue;
            }

            Point P(int i)
            {
                double x = plot.Left + plot.Width * i / (values.Count - 1);
                double y = plot.Bottom - Math.Clamp(Safe(values[i]) / max, 0, 1) * plot.Height;
                return new Point(x, y);
            }

            if (BreakOnGaps && !FillArea)
            {
                DrawWithGaps(dc, brush, values, startIdx, P);
                continue;
            }

            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                var first = P(startIdx);
                ctx.BeginFigure(FillArea ? new Point(first.X, plot.Bottom) : first, FillArea, false);
                if (FillArea) ctx.LineTo(first, false, false);
                for (int i = startIdx + 1; i < values.Count; i++) ctx.LineTo(P(i), true, true);
                if (FillArea) ctx.LineTo(new Point(plot.Right, plot.Bottom), false, false);
            }
            geo.Freeze();

            Brush? fill = null;
            // Se decide por el valor (no por cómo se asignó): dentro de una plantilla, como en el widget, el valor no es «local».
            bool customFill = FillTopOpacity != (double)FillTopOpacityProperty.DefaultMetadata.DefaultValue || FillBottomOpacity > 0;
            if (FillArea && !customFill && brush is SolidColorBrush appBrush)
            {
                // gráficos de la app: el relleno suave de siempre
                var c = appBrush.Color;
                fill = new LinearGradientBrush(Color.FromArgb(series.Count > 1 ? (byte)45 : (byte)85, c.R, c.G, c.B),
                                               Color.FromArgb(0, c.R, c.G, c.B), 90);
                fill.Freeze();
            }
            else if (FillArea)
            {
                // El degradé se mide sobre toda el área del gráfico (no sobre la figura): el relleno se ve parejo
                // aunque la línea esté baja, también en gráficos chicos como los del widget.
                var c = brush is SolidColorBrush scb ? scb.Color
                      : brush is GradientBrush gb && gb.GradientStops.Count > 0 ? gb.GradientStops[0].Color : Colors.DodgerBlue;
                double aTop = Math.Clamp(FillTopOpacity, 0, 1) * (series.Count > 1 ? 0.55 : 1), aBottom = Math.Clamp(FillBottomOpacity, 0, 1);
                fill = new LinearGradientBrush
                {
                    MappingMode = BrushMappingMode.Absolute,
                    StartPoint = new Point(0, plot.Top), EndPoint = new Point(0, plot.Bottom),
                    GradientStops =
                    {
                        new GradientStop(Color.FromArgb((byte)(aTop * 255), c.R, c.G, c.B), 0),
                        new GradientStop(Color.FromArgb((byte)(aBottom * 255), c.R, c.G, c.B), 1),
                    },
                };
                fill.Freeze();
            }
            var pen = new Pen(brush, 2) { LineJoin = PenLineJoin.Round };
            dc.DrawGeometry(fill, pen, geo);

            var last = P(values.Count - 1);
            dc.DrawEllipse(brush, null, last, 3.2, 3.2);
            dc.DrawEllipse(WithAlpha(brush, 60), null, last, 7, 7);
        }
    }

    private static void DrawWithGaps(DrawingContext dc, Brush brush, IReadOnlyList<double> values, int start, Func<int, Point> at)
    {
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            bool open = false;
            for (int i = start; i < values.Count; i++)
            {
                if (double.IsNaN(values[i])) { open = false; continue; }
                if (!open) ctx.BeginFigure(at(i), false, false);
                else ctx.LineTo(at(i), true, true);
                open = true;
            }
        }
        geo.Freeze();
        dc.DrawGeometry(null, new Pen(brush, 2) { LineJoin = PenLineJoin.Round }, geo);
        if (values.Count > start && !double.IsNaN(values[^1])) dc.DrawEllipse(brush, null, at(values.Count - 1), 3.2, 3.2);
    }

    private string FormatAxis(double v)
    {
        string unit = Unit ?? "";
        return v >= 100 || v == 0 ? $"{v:0}{unit}" : v >= 10 ? $"{v:0}{unit}" : $"{v:0.#}{unit}";
    }

    private static double NiceCeiling(double v)
    {
        double exp = Math.Pow(10, Math.Floor(Math.Log10(v)));
        double f = v / exp;
        double nice = f <= 1 ? 1 : f <= 2 ? 2 : f <= 2.5 ? 2.5 : f <= 5 ? 5 : 10;
        return nice * exp;
    }
}
