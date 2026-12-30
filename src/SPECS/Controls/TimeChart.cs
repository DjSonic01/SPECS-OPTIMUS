using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Specs.Core;

namespace Specs.Controls;

/// <summary>Una línea del gráfico: un valor (o nada) por cada momento.</summary>
public sealed record TimeSeries(string ColorKey, bool Dashed, IReadOnlyList<double?> Values);

/// <summary>Un renglón del recuadro que aparece sobre un punto.</summary>
public sealed record TipLine(string Text, string ColorKey, bool Bold = false);

/// <summary>Todo lo que dibuja un <see cref="TimeChart"/>.</summary>
public sealed class TimeChartData
{
    public static readonly TimeChartData Empty = new();
    public DateTime From { get; init; }
    public DateTime To { get; init; }
    public IReadOnlyList<DateTime> Times { get; init; } = Array.Empty<DateTime>();
    /// <summary>Cuánto dura cada momento; define qué salto es un hueco.</summary>
    public IReadOnlyList<TimeSpan> Spans { get; init; } = Array.Empty<TimeSpan>();
    public List<TimeSeries> Series { get; init; } = new();
    public double Max { get; set; } = 100;
    public string Unit { get; init; } = "";
    public Func<int, List<TipLine>>? Tip { get; init; }
}

/// <summary>Gráfico con eje de tiempo: los huecos quedan como huecos y cada punto se puede consultar (mouse, toque o flechas).</summary>
public sealed class TimeChart : ChartBase
{
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(
        nameof(Data), typeof(TimeChartData), typeof(TimeChart),
        new FrameworkPropertyMetadata(TimeChartData.Empty, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((TimeChart)d)._index = -1));

    public static readonly DependencyProperty PanelBrushProperty = DependencyProperty.Register(
        nameof(PanelBrush), typeof(Brush), typeof(TimeChart), new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    public TimeChartData Data { get => (TimeChartData)GetValue(DataProperty); set => SetValue(DataProperty, value); }
    public Brush PanelBrush { get => (Brush)GetValue(PanelBrushProperty); set => SetValue(PanelBrushProperty, value); }

    private int _index = -1;
    private Rect _plot;

    public TimeChart()
    {
        SetResourceReference(PanelBrushProperty, "PanelBrush");
        Focusable = true;
    }

    private double X(TimeChartData d, DateTime t)
    {
        double total = (d.To - d.From).Ticks;
        return total <= 0 ? _plot.Left : _plot.Left + Math.Clamp((t - d.From).Ticks / total, 0, 1) * _plot.Width;
    }

    private double Y(TimeChartData d, double max, double v) => _plot.Bottom - Math.Clamp(v / max, 0, 1) * _plot.Height;

    protected override void Render(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));   // para recibir el mouse en todo el control
        var d = Data ?? TimeChartData.Empty;
        const double left = 52, bottom = 18;
        if (w < left + 20 || h < bottom + 20) return;
        _plot = new Rect(left, 6, w - left - 8, h - bottom - 8);

        double max = d.Max;
        foreach (var s in d.Series)
            foreach (var v in s.Values)
                if (v > max) max = v.Value;
        max = Math.Max(Safe(max, 100), 1e-6);

        var grid = new Pen((TryFindResource("GridLineBrush") as Brush) ?? TrackBrush, 1) { DashStyle = new DashStyle(new double[] { 3, 3 }, 0) };
        for (int i = 0; i <= 4; i++)
        {
            double y = _plot.Top + _plot.Height * i / 4, v = max * (4 - i) / 4;
            dc.DrawLine(grid, new Point(_plot.Left, y), new Point(_plot.Right, y));
            var ft = Text((v >= 10 || v == 0 ? v.ToString("0") : v.ToString("0.#")) + (d.Unit.Length > 0 ? " " + d.Unit : ""), 10, DimForeground);
            dc.DrawText(ft, new Point(Math.Max(0, left - ft.Width - 6), y - ft.Height / 2));
        }
        DrawTimeAxis(dc, d, grid);

        foreach (var s in d.Series)
        {
            var brush = (TryFindResource(s.ColorKey) as Brush) ?? Brushes.DodgerBlue;
            var pen = new Pen(brush, 1.8) { LineJoin = PenLineJoin.Round };
            if (s.Dashed) pen.DashStyle = new DashStyle(new double[] { 4, 2.5 }, 0);
            var index = Enumerable.Range(0, Math.Min(s.Values.Count, d.Times.Count)).Where(i => s.Values[i] is not null).ToList();
            foreach (var (first, last) in HistoryRules.Segments(index.Select(i => (d.Times[i], d.Spans[i])).ToList()))
            {
                Point P(int k) => new(X(d, d.Times[index[k]]), Y(d, max, s.Values[index[k]]!.Value));
                if (first == last) { dc.DrawEllipse(brush, null, P(first), 2.5, 2.5); continue; }
                var geo = new StreamGeometry();
                using (var ctx = geo.Open())
                {
                    ctx.BeginFigure(P(first), false, false);
                    for (int k = first + 1; k <= last; k++) ctx.LineTo(P(k), true, true);
                }
                geo.Freeze();
                dc.DrawGeometry(null, pen, geo);
            }
        }
        if (_index >= 0 && _index < d.Times.Count && d.Tip is not null) DrawTip(dc, d, max);
    }

    /// <summary>Marcas en horas, días o meses según el período.</summary>
    private void DrawTimeAxis(DrawingContext dc, TimeChartData d, Pen grid)
    {
        var total = d.To - d.From;
        if (total <= TimeSpan.Zero) return;
        bool hours = total <= TimeSpan.FromDays(1.05);
        bool months = total > TimeSpan.FromDays(75);
        int fit = Math.Max(2, (int)(_plot.Width / 70));
        var marks = new List<DateTime>();
        if (hours)
        {
            int step = new[] { 1, 2, 3, 4, 6, 12 }.FirstOrDefault(s => total.TotalHours / s <= fit, 12);
            for (var t = d.From.Date; t <= d.To; t = t.AddHours(step)) if (t >= d.From) marks.Add(t);
        }
        else if (months)
        {
            int step = Math.Max(1, (int)Math.Ceiling(total.TotalDays / 30.4 / fit));
            for (var t = new DateTime(d.From.Year, d.From.Month, 1); t <= d.To; t = t.AddMonths(step)) if (t >= d.From) marks.Add(t);
        }
        else
        {
            int step = Math.Max(1, (int)Math.Ceiling(total.TotalDays / fit));
            for (var t = d.From.Date; t <= d.To; t = t.AddDays(step)) if (t >= d.From) marks.Add(t);
        }
        foreach (var t in marks)
        {
            double x = X(d, t);
            dc.DrawLine(grid, new Point(x, _plot.Top), new Point(x, _plot.Bottom));
            var ft = Text(t.ToString(hours ? "HH:mm" : months ? "MMM yy" : "d/M", L.Culture), 10, DimForeground);
            dc.DrawText(ft, new Point(Math.Clamp(x - ft.Width / 2, 0, ActualWidth - ft.Width), _plot.Bottom + 3));
        }
    }

    private void DrawTip(DrawingContext dc, TimeChartData d, double max)
    {
        double x = X(d, d.Times[_index]);
        dc.DrawLine(new Pen(DimForeground, 1), new Point(x, _plot.Top), new Point(x, _plot.Bottom));
        foreach (var s in d.Series)
            if (_index < s.Values.Count && s.Values[_index] is { } v)
                dc.DrawEllipse((TryFindResource(s.ColorKey) as Brush) ?? Brushes.DodgerBlue, null, new Point(x, Y(d, max, v)), 4, 4);

        var texts = d.Tip!(_index).Select(l => (Line: l, Text: Text(l.Text, 11.5, Foreground, l.Bold))).ToList();
        foreach (var t in texts) { t.Text.MaxTextWidth = 320; t.Text.MaxLineCount = 1; t.Text.Trimming = TextTrimming.CharacterEllipsis; }
        double width = texts.Max(t => t.Text.Width) + 34, height = texts.Sum(t => t.Text.Height + 2) + 14;
        double bx = x + 12 + width <= ActualWidth ? x + 12 : Math.Max(0, x - 12 - width);
        double by = Math.Max(0, Math.Min(_plot.Top, ActualHeight - height));
        dc.DrawRoundedRectangle(PanelBrush, new Pen(TrackBrush, 1), R(bx, by, width, height), 8, 8);
        double y = by + 7;
        foreach (var (line, text) in texts)
        {
            if (line.ColorKey.Length > 0 && TryFindResource(line.ColorKey) is Brush mark)
                dc.DrawRoundedRectangle(mark, null, R(bx + 10, y + text.Height / 2 - 4, 8, 8), 2, 2);
            dc.DrawText(text, new Point(bx + 24, y));
            y += text.Height + 2;
        }
    }

    private void Pick(double x)
    {
        var d = Data;
        int best = -1;
        double distance = double.MaxValue;
        for (int i = 0; i < d.Times.Count; i++)
        {
            double dx = Math.Abs(X(d, d.Times[i]) - x);
            if (dx < distance) { distance = dx; best = i; }
        }
        // lejos de todo punto (un hueco) no se muestra nada
        Select(distance <= 14 ? best : -1);
    }

    private void Select(int index)
    {
        if (index == _index) return;
        _index = index;
        InvalidateVisual();
    }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Pick(e.GetPosition(this).X); }
    // marcado como atendido: si no, la página con barra de desplazamiento se queda con el foco
    protected override void OnMouseDown(MouseButtonEventArgs e) { base.OnMouseDown(e); Focus(); Pick(e.GetPosition(this).X); e.Handled = true; }
    protected override void OnTouchDown(TouchEventArgs e) { base.OnTouchDown(e); Pick(e.GetTouchPoint(this).Position.X); }
    protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); if (!IsKeyboardFocused) Select(-1); }
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnLostKeyboardFocus(e); Select(-1); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int count = Data.Times.Count;
        if (count == 0) return;
        int? to = e.Key switch
        {
            Key.Left => _index < 0 ? count - 1 : Math.Max(0, _index - 1),
            Key.Right => _index < 0 ? 0 : Math.Min(count - 1, _index + 1),
            Key.Home => 0,
            Key.End => count - 1,
            Key.Escape => -1,
            _ => null,
        };
        if (to is not { } i) return;
        Select(i);
        e.Handled = true;
    }
}
