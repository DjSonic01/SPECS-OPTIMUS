using System.Collections;
using System.Windows;
using System.Windows.Media;

namespace Specs.Controls;

/// <summary>Zona de temperatura que se pinta sobre el mapa de la placa de video.</summary>
public interface IHeatZone
{
    /// <summary>core, hotspot, memory, vrcore, vrmem, vrsoc, psu, board, inlet, outlet, liquid, plx.</summary>
    string Key { get; }
    /// <summary>Nombre corto para la etiqueta («Chip», «VRAM»…).</summary>
    string Short { get; }
    double Value { get; }
    bool HasValue { get; }
}

/// <summary>
/// Dibujo de una placa de video genérica (sin marcas) vista desde arriba, sin el disipador: chip gráfico con su
/// punto caliente, memorias alrededor, reguladores de voltaje, conector de energía y PCI Express. Cada zona que el
/// modelo informa se pinta con un color de cámara térmica según su temperatura; las que no tienen sensor quedan grises.
/// </summary>
public sealed class GpuBoardMap : ChartBase
{
    public static readonly DependencyProperty ZonesProperty = DependencyProperty.Register(
        nameof(Zones), typeof(IEnumerable), typeof(GpuBoardMap),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnCollectionPropertyChanged));

    public static readonly DependencyProperty VersionProperty = DependencyProperty.Register(
        nameof(Version), typeof(int), typeof(GpuBoardMap), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShowLegendProperty = DependencyProperty.Register(
        nameof(ShowLegend), typeof(bool), typeof(GpuBoardMap), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public IEnumerable? Zones { get => (IEnumerable?)GetValue(ZonesProperty); set => SetValue(ZonesProperty, value); }
    public int Version { get => (int)GetValue(VersionProperty); set => SetValue(VersionProperty, value); }
    public bool ShowLegend { get => (bool)GetValue(ShowLegendProperty); set => SetValue(ShowLegendProperty, value); }

    // Escala de cámara térmica: azul (frío) → verde → amarillo → naranja → rojo → magenta (muy caliente).
    private static readonly (double T, Color C)[] Ramp =
    {
        (25, Color.FromRgb(0x3B, 0x82, 0xF6)), (45, Color.FromRgb(0x06, 0xB6, 0xD4)), (58, Color.FromRgb(0x22, 0xC5, 0x5E)),
        (70, Color.FromRgb(0xEA, 0xB3, 0x08)), (82, Color.FromRgb(0xF9, 0x73, 0x16)), (95, Color.FromRgb(0xEF, 0x44, 0x44)),
        (110, Color.FromRgb(0xDB, 0x27, 0x77)),
    };

    public static Color Heat(double t)
    {
        if (double.IsNaN(t) || t <= Ramp[0].T) return Ramp[0].C;
        for (int i = 1; i < Ramp.Length; i++)
        {
            if (t > Ramp[i].T) continue;
            double f = (t - Ramp[i - 1].T) / (Ramp[i].T - Ramp[i - 1].T);
            Color a = Ramp[i - 1].C, b = Ramp[i].C;
            return Color.FromRgb((byte)(a.R + (b.R - a.R) * f), (byte)(a.G + (b.G - a.G) * f), (byte)(a.B + (b.B - a.B) * f));
        }
        return Ramp[^1].C;
    }

    private static SolidColorBrush Solid(Color c, byte alpha = 255)
    {
        var b = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
        b.Freeze();
        return b;
    }

    private static readonly Brush Pcb = Solid(Color.FromRgb(0x15, 0x1C, 0x24));
    private static readonly Pen PcbEdge = MakePen(Color.FromRgb(0x2E, 0x3A, 0x47), 1);
    private static readonly Brush Missing = Solid(Color.FromRgb(0x4A, 0x55, 0x61));
    private static readonly Brush Substrate = Solid(Color.FromRgb(0x2F, 0x39, 0x44));
    private static readonly Brush Dark = Solid(Color.FromRgb(0x0B, 0x0F, 0x14));
    private static readonly Brush Gold = Solid(Color.FromRgb(0xC9, 0xA2, 0x27));
    private static readonly Brush PillBack = Solid(Color.FromArgb(0xE0, 0x0C, 0x11, 0x17), 0xE0);
    private static readonly Brush LabelGrey = Solid(Color.FromRgb(0xC8, 0xD0, 0xD9));
    private static readonly Pen ChipEdge = MakePen(Color.FromArgb(0x90, 0, 0, 0), 0.8);

    private static Pen MakePen(Color c, double w) { var p = new Pen(new SolidColorBrush(c), w); p.Freeze(); return p; }

    protected override void Render(DrawingContext dc)
    {
        var zones = new Dictionary<string, IHeatZone>();
        foreach (var z in Enumerate(Zones).OfType<IHeatZone>())
            if (z.HasValue && !zones.ContainsKey(z.Key)) zones[z.Key] = z;

        const double DW = 230, DH = 100;
        double legendH = ShowLegend ? 18 : 0;
        double sc = Math.Min(ActualWidth / DW, (ActualHeight - legendH) / DH);
        if (sc <= 0.2 || double.IsNaN(sc)) return;
        double ox = (ActualWidth - DW * sc) / 2, oy = Math.Max(0, (ActualHeight - legendH - DH * sc) / 2);
        Rect D(double x, double y, double w, double h) => R(ox + x * sc, oy + y * sc, w * sc, h * sc);
        Point P(double x, double y) => new(ox + x * sc, oy + y * sc);
        double? T(string key) => zones.TryGetValue(key, out var z) ? z.Value : null;
        Brush Fill(double? t, byte alpha = 235) => t is { } v ? Solid(Heat(v), alpha) : Missing;

        void Glow(double cx, double cy, double? t, double baseR)
        {
            if (t is not { } v) return;
            var c = Heat(v);
            double r = (baseR + Math.Clamp((v - 30) / 70, 0, 1) * baseR * 1.4) * sc;
            var g = new RadialGradientBrush(Color.FromArgb(150, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B));
            g.Freeze();
            dc.DrawEllipse(g, null, P(cx, cy), r, r);
        }

        // --- placa (PCB) y soporte de salidas de video
        var metal = new LinearGradientBrush(Color.FromRgb(0xA7, 0xB0, 0xBA), Color.FromRgb(0x5E, 0x66, 0x70), 90);
        metal.Freeze();
        dc.DrawRoundedRectangle(metal, null, D(0, 3, 7, 88), 1.5 * sc, 1.5 * sc);
        for (int i = 0; i < 4; i++) dc.DrawRoundedRectangle(Dark, null, D(1.6, 10 + i * 19, 3.8, 12), 1 * sc, 1 * sc);

        dc.DrawRoundedRectangle(Pcb, PcbEdge, D(7, 6, 218, 80), 4 * sc, 4 * sc);
        if (T("board") is { } tb) dc.DrawRoundedRectangle(Solid(Heat(tb), 46), null, D(7, 6, 218, 80), 4 * sc, 4 * sc);
        // pistas decorativas
        var trace = MakePen(Color.FromArgb(0x30, 0x7A, 0x8C, 0x9E), Math.Max(0.6, 0.35 * sc));
        for (int i = 0; i < 5; i++)
        {
            dc.DrawLine(trace, P(116, 30 + i * 6), P(138, 30 + i * 6));
            dc.DrawLine(trace, P(34, 30 + i * 6), P(44, 30 + i * 6));
        }

        // PCI Express (contactos dorados) y conector de energía
        dc.DrawRectangle(Gold, null, D(34, 86, 12, 7));
        dc.DrawRectangle(Gold, null, D(48, 86, 80, 7));
        var gap = MakePen(Color.FromArgb(0x70, 0x6B, 0x55, 0x10), Math.Max(0.5, 0.3 * sc));
        for (double x = 36; x < 128; x += 3) if (x is < 46 or > 48) dc.DrawLine(gap, P(x, 87), P(x, 92.5));
        dc.DrawRoundedRectangle(Dark, PcbEdge, D(194, 8, 24, 9), 1 * sc, 1 * sc);
        for (int i = 0; i < 6; i++) dc.DrawEllipse(Missing, null, P(197.5 + i * 3.4, 12.5), 1.1 * sc, 1.1 * sc);

        // --- brillos de calor (debajo de los componentes)
        double? tCore = T("core"), tHot = T("hotspot"), tMem = T("memory");
        double? tVr = T("vrcore") ?? T("psu");
        Glow(80, 45, tCore, 14);
        Glow(80, 45, tMem, 22);
        Glow(147, 44, tVr, 12);
        Glow(174, 20, T("vrmem"), 8);
        Glow(174, 50, T("vrsoc"), 8);
        Glow(25, 67, T("plx"), 7);

        // --- memorias alrededor del chip (10 posiciones)
        var mem = Fill(tMem, 225);
        foreach (var (x, y, w, h) in new (double, double, double, double)[]
                 {
                     (59, 11, 12, 9), (74, 11, 12, 9), (89, 11, 12, 9),
                     (59, 70, 12, 9), (74, 70, 12, 9), (89, 70, 12, 9),
                     (45, 32, 9, 12), (45, 48, 9, 12), (106, 32, 9, 12), (106, 48, 9, 12),
                 })
            dc.DrawRoundedRectangle(mem, ChipEdge, D(x, y, w, h), 0.8 * sc, 0.8 * sc);

        // --- chip gráfico: sustrato, silicio y retícula
        dc.DrawRoundedRectangle(Substrate, ChipEdge, D(58, 24, 44, 42), 2 * sc, 2 * sc);
        dc.DrawRoundedRectangle(Fill(tCore, 240), ChipEdge, D(64, 29, 32, 32), 1.5 * sc, 1.5 * sc);
        var grid = MakePen(Color.FromArgb(0x28, 0, 0, 0), Math.Max(0.5, 0.3 * sc));
        for (int i = 1; i < 4; i++)
        {
            dc.DrawLine(grid, P(64 + i * 8, 29), P(64 + i * 8, 61));
            dc.DrawLine(grid, P(64, 29 + i * 8), P(96, 29 + i * 8));
        }

        // --- reguladores de voltaje: columna principal (chip) y dos grupos chicos (memoria y SoC)
        var vr = Fill(tVr, 230);
        for (int i = 0; i < 6; i++)
        {
            dc.DrawRoundedRectangle(vr, ChipEdge, D(140, 12 + i * 11, 14, 9), 1.2 * sc, 1.2 * sc);
            dc.DrawRectangle(Dark, null, D(156, 13.5 + i * 11, 4, 6));
        }
        var vrm = Fill(T("vrmem"), 230);
        var vrs = Fill(T("vrsoc"), 230);
        for (int i = 0; i < 2; i++)
        {
            dc.DrawRoundedRectangle(vrm, ChipEdge, D(168, 12 + i * 10, 12, 8), 1.2 * sc, 1.2 * sc);
            dc.DrawRoundedRectangle(vrs, ChipEdge, D(168, 42 + i * 10, 12, 8), 1.2 * sc, 1.2 * sc);
        }
        // capacitores
        var cap = Solid(Color.FromRgb(0x3A, 0x44, 0x50));
        for (int i = 0; i < 5; i++) dc.DrawEllipse(cap, ChipEdge, P(188 + (i % 2) * 7, 30 + i * 9), 2.6 * sc, 2.6 * sc);

        // puente PCIe (sólo en las placas que lo tienen e informan)
        if (T("plx") is { } tp) dc.DrawRoundedRectangle(Solid(Heat(tp)), ChipEdge, D(20, 62, 10, 10), 1 * sc, 1 * sc);

        // refrigeración líquida: bloque de agua sobre el chip y caños hacia arriba
        if (T("liquid") is { } tl)
        {
            var water = new Pen(Solid(Heat(tl), 200), Math.Max(1.5, 1.4 * sc)) { DashStyle = DashStyles.Dash };
            water.Freeze();
            dc.DrawRoundedRectangle(null, water, D(52, 19, 56, 52), 5 * sc, 5 * sc);
            var tube = new Pen(Solid(Heat(tl), 220), Math.Max(2, 2.4 * sc));
            tube.Freeze();
            dc.DrawLine(tube, P(72, 19), P(72, 0));
            dc.DrawLine(tube, P(88, 19), P(88, 0));
        }

        // punto caliente: marca sobre el chip
        if (tHot is { } th)
        {
            var hc = Heat(th);
            var hg = new RadialGradientBrush(Color.FromArgb(220, hc.R, hc.G, hc.B), Color.FromArgb(0, hc.R, hc.G, hc.B));
            hg.Freeze();
            dc.DrawEllipse(hg, null, P(89, 35), 7 * sc, 7 * sc);
        }

        // --- etiquetas con el valor de cada zona
        double fs = Math.Clamp(4.4 * sc, 9, 12.5);
        void Pill(string key, double x, double y, bool showMissing)
        {
            zones.TryGetValue(key, out var z);
            if (z is null && !showMissing) return;
            string label = Specs.Core.L.T(z?.Short ?? ShortFor(key));
            string val = z is null ? "—" : $"{z.Value:0} °C";
            var white = Brushes.White;
            var ftL = new System.Windows.Media.FormattedText(label + " ", System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                UiFont, fs, LabelGrey, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            var ftV = new System.Windows.Media.FormattedText(val, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                UiFontBold, fs, white, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            double dot = fs * 0.62, pad = fs * 0.45;
            double w = pad + dot + pad * 0.7 + ftL.Width + ftV.Width + pad, h = ftV.Height + pad * 0.6;
            var c = P(x, y);
            double left = Math.Clamp(c.X - w / 2, 0, Math.Max(0, ActualWidth - w));
            double top = Math.Clamp(c.Y - h / 2, 0, Math.Max(0, ActualHeight - legendH - h));
            var border = new Pen(z is null ? Missing : Solid(Heat(z.Value)), 1);
            border.Freeze();
            dc.DrawRoundedRectangle(PillBack, border, new Rect(left, top, w, h), h / 2, h / 2);
            dc.DrawEllipse(z is null ? Missing : Solid(Heat(z.Value)), null, new Point(left + pad + dot / 2, top + h / 2), dot / 2, dot / 2);
            dc.DrawText(ftL, new Point(left + pad + dot + pad * 0.7, top + (h - ftL.Height) / 2));
            dc.DrawText(ftV, new Point(left + pad + dot + pad * 0.7 + ftL.Width, top + (h - ftV.Height) / 2));
        }

        Pill("memory", 80, 15.5, true);
        Pill("hotspot", 80, 39, true);
        Pill("core", 80, 52, true);
        Pill(zones.ContainsKey("vrcore") ? "vrcore" : "psu", 147, 72, false);
        Pill("vrmem", 174, 21, false);
        Pill("vrsoc", 174, 47, false);
        if (zones.ContainsKey("vrcore")) Pill("psu", 206, 24, false);
        Pill("board", 204, 78, false);
        Pill("plx", 25, 78, false);
        Pill("liquid", 80, 3, false);
        Pill("inlet", 204, 64, false);
        Pill("outlet", 24, 46, false);

        if (!ShowLegend) return;
        // --- referencia de colores
        double ly = oy + DH * sc + 4, lw = Math.Min(180, ActualWidth * 0.45), lx = (ActualWidth - lw) / 2;
        var stops = new GradientStopCollection(Ramp.Where(r => r.T <= 100).Select(r => new GradientStop(r.C, (r.T - 25) / 75.0)));
        var lg = new LinearGradientBrush(stops, 0);
        lg.Freeze();
        dc.DrawRoundedRectangle(lg, null, R(lx, ly + 3, lw, 6), 3, 3);
        var dim = DimForeground;
        var a = Text("25 °C", 9.5, dim);
        var b = Text("100 °C", 9.5, dim);
        dc.DrawText(a, new Point(lx - a.Width - 6, ly + 6 - a.Height / 2));
        dc.DrawText(b, new Point(lx + lw + 6, ly + 6 - b.Height / 2));
        var miss = Text("sin sensor", 9.5, dim);
        double mx = lx + lw + 12 + b.Width;
        if (mx + 14 + miss.Width < ActualWidth)
        {
            dc.DrawRoundedRectangle(Missing, null, R(mx, ly + 2, 8, 8), 2, 2);
            dc.DrawText(miss, new Point(mx + 11, ly + 6 - miss.Height / 2));
        }
    }

    private static string ShortFor(string key) => key switch
    {
        "core" => "Chip",
        "hotspot" => "Pico",
        "memory" => "VRAM",
        _ => key,
    };
}
