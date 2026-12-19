using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Specs.Controls;

/// <summary>Reloj de agujas para el widget: se dibuja solo y se actualiza cada segundo mientras está visible.</summary>
public sealed class AnalogClock : ChartBase
{
    public static readonly DependencyProperty HandBrushProperty = DependencyProperty.Register(
        nameof(HandBrush), typeof(Brush), typeof(AnalogClock), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
        nameof(Accent), typeof(Brush), typeof(AnalogClock), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ShowSecondsProperty = DependencyProperty.Register(
        nameof(ShowSeconds), typeof(bool), typeof(AnalogClock), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Color de las agujas de hora y minutos (el del texto del widget).</summary>
    public Brush HandBrush { get => (Brush)GetValue(HandBrushProperty); set => SetValue(HandBrushProperty, value); }
    /// <summary>Color del segundero y del punto central (si es null, el color de acento).</summary>
    public Brush? Accent { get => (Brush?)GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
    public bool ShowSeconds { get => (bool)GetValue(ShowSecondsProperty); set => SetValue(ShowSecondsProperty, value); }

    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromSeconds(1) };

    public AnalogClock()
    {
        _timer.Tick += (_, _) => InvalidateVisual();
        Loaded += (_, _) => UpdateTimer();
        Unloaded += (_, _) => _timer.Stop();
        IsVisibleChanged += (_, _) => UpdateTimer();
    }

    private void UpdateTimer()
    {
        if (IsLoaded && IsVisible) { if (!_timer.IsEnabled) { _timer.Start(); InvalidateVisual(); } }
        else _timer.Stop();
    }

    protected override void Render(DrawingContext dc)
    {
        double size = Math.Min(ActualWidth, ActualHeight);
        if (size < 16) return;
        var c = new Point(ActualWidth / 2, ActualHeight / 2);
        double r = size / 2 - 1.5;
        var accent = Accent ?? (TryFindResource("AccentBrush") as Brush) ?? Brushes.DeepSkyBlue;

        // esfera
        dc.DrawEllipse(WithAlpha(TrackBrush, 60), new Pen(WithAlpha(DimForeground, 150), Math.Max(1, size * 0.025)), c, r, r);
        // marcas de las horas (las de 12, 3, 6 y 9 más largas)
        for (int i = 0; i < 12; i++)
        {
            double a = i * Math.PI / 6;
            double r1 = r * 0.92, r2 = r * (i % 3 == 0 ? 0.72 : 0.82);
            var pen = new Pen(i % 3 == 0 ? HandBrush : DimForeground, Math.Max(1, size * (i % 3 == 0 ? 0.045 : 0.028))) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.DrawLine(pen, new Point(c.X + r1 * Math.Sin(a), c.Y - r1 * Math.Cos(a)), new Point(c.X + r2 * Math.Sin(a), c.Y - r2 * Math.Cos(a)));
        }

        var now = DateTime.Now;
        double sec = now.Second, min = now.Minute + sec / 60, hour = now.Hour % 12 + min / 60;
        Hand(dc, c, hour * Math.PI / 6, r * 0.5, Math.Max(1.6, size * 0.075), HandBrush);
        Hand(dc, c, min * Math.PI / 30, r * 0.76, Math.Max(1.3, size * 0.05), HandBrush);
        if (ShowSeconds && size >= 28) Hand(dc, c, sec * Math.PI / 30, r * 0.84, Math.Max(0.8, size * 0.02), accent, tail: r * 0.16);
        dc.DrawEllipse(accent, null, c, Math.Max(1.5, size * 0.05), Math.Max(1.5, size * 0.05));
    }

    private static void Hand(DrawingContext dc, Point c, double angle, double len, double width, Brush brush, double tail = 0)
    {
        var pen = new Pen(brush, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawLine(pen, new Point(c.X - tail * Math.Sin(angle), c.Y + tail * Math.Cos(angle)), new Point(c.X + len * Math.Sin(angle), c.Y - len * Math.Cos(angle)));
    }
}
