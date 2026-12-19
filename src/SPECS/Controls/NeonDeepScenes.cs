using System.Windows;
using System.Windows.Media;

namespace Specs.Controls;

/// <summary>
/// Fondos animados de las variantes de DJ Neón (Láser, Vinilo y Pulso) y de las skins submarinas (Ciudad Abisal y
/// Fosa Bioluminiscente). Todo es dibujo vectorial propio, sin imágenes ni personajes de terceros: las partes fijas
/// se arman una vez por tamaño y en cada cuadro sólo se dibuja lo que se mueve.
/// </summary>
public sealed class NeonDeepScenes
{
    public static bool Handles(string deco) => deco is "djlaser" or "djvinyl" or "djpulse" or "abyss" or "biolum";

    private readonly Random _rnd = new(1985);
    private double _t;
    private DrawingGroup? _static;
    private (string deco, double w, double h) _staticKey;

    // «música»: espectro y golpe de bombo a 124 BPM
    private readonly double[] _spec = new double[48], _specTarget = new double[48];
    private double _kick, _beat;

    private struct P { public double X, Y, R, Vx, Vy, Phase, Life; }
    private P[] _p = Array.Empty<P>();
    private string _pDeco = "";
    private double _subX = double.NaN, _mantaX = double.NaN;
    private readonly List<(Point P, double W, double H)> _windows = new();   // ventanas de la ciudad abisal

    private static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
    private static Color A(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);
    private static SolidColorBrush S(Color c, byte a) { var b = new SolidColorBrush(A(c, a)); b.Freeze(); return b; }
    private static T Frozen<T>(T f) where T : Freezable { f.Freeze(); return f; }
    private static byte Clamp(double v) => (byte)Math.Clamp(v, 0, 255);

    // ------------------------------------------------------------ animación
    public void Step(string deco, double w, double h)
    {
        if (w < 40 || h < 40) return;
        const double dt = 0.05;
        _t += dt;
        _beat += dt;
        if (_beat >= 60.0 / 124) { _beat -= 60.0 / 124; _kick = 1; } else _kick *= 0.82;

        if (deco.StartsWith("dj"))
            for (int i = 0; i < _spec.Length; i++)
            {
                double band = i / (double)(_spec.Length - 1);
                if (_rnd.NextDouble() < 0.3)
                    _specTarget[i] = Math.Clamp((0.15 + 0.8 * Math.Pow(_rnd.NextDouble(), 1.3)) * (1 - 0.5 * band), 0.05, 1);
                if (_kick > 0.95 && band < 0.3) _specTarget[i] = Math.Min(1, _specTarget[i] + 0.45);
                double d = _specTarget[i] - _spec[i];
                _spec[i] += d > 0 ? d * 0.55 : d * 0.14;
            }

        EnsureParticles(deco, w, h);
        for (int i = 0; i < _p.Length; i++)
        {
            ref var p = ref _p[i];
            switch (deco)
            {
                case "djlaser":                       // humo que se desplaza
                    p.X += p.Vx;
                    if (p.X - p.R > w) p.X = -p.R;
                    break;
                case "djvinyl":                       // motas de luz que suben
                    p.Y -= p.Vy; p.X += Math.Sin(_t + p.Phase) * 0.3;
                    if (p.Y < -10) { p.Y = h + 10; p.X = _rnd.NextDouble() * w; }
                    break;
                case "djpulse":                       // chispas que salen del centro
                    p.X += p.Vx * (1 + _kick * 1.5); p.Y += p.Vy * (1 + _kick * 1.5); p.Life -= 0.012;
                    if (p.Life <= 0 || p.X < -20 || p.X > w + 20 || p.Y < -20 || p.Y > h + 20) SpawnSpark(ref p, w, h);
                    break;
                case "abyss":
                    if (p.Phase < 0) { p.Y -= p.Vy; p.X += Math.Sin(_t * 2 + p.X) * 0.3; if (p.Y < h * 0.1) ResetBubble(ref p, w, h); }   // burbujas
                    else { p.Y += p.Vy; p.X += Math.Sin(_t * 0.5 + p.Phase) * 0.15; if (p.Y > h) { p.Y = -4; p.X = _rnd.NextDouble() * w; } }   // nieve marina
                    break;
                case "biolum":
                    if (p.R > 6)                      // medusas: avanzan con cada latido
                    {
                        double pulse = Math.Max(0, Math.Sin(_t * 2.2 + p.Phase));
                        p.Y -= 0.18 + 0.55 * pulse; p.X += Math.Sin(_t * 0.3 + p.Phase) * 0.35;
                        if (p.Y < -p.R * 4) { p.Y = h + p.R * 3; p.X = w * (0.05 + _rnd.NextDouble() * 0.9); }
                    }
                    else { p.X += p.Vx; p.Y += Math.Sin(_t * 0.6 + p.Phase) * 0.12; if (p.X > w + 4) p.X = -4; }   // plancton
                    break;
            }
        }
        double scale = Math.Clamp(w / 1400, 0.7, 1.4);
        if (deco == "abyss") { if (double.IsNaN(_subX)) _subX = w * 0.2; _subX += 0.55 * scale; if (_subX > w + 260 * scale) _subX = -260 * scale; }
        if (deco == "biolum") { if (double.IsNaN(_mantaX)) _mantaX = w * 0.35; _mantaX += 0.9 * scale; if (_mantaX > w + 700 * scale) _mantaX = -500 * scale; }
    }

    private void SpawnSpark(ref P p, double w, double h)
    {
        double a = _rnd.NextDouble() * Math.PI * 2, sp = 0.6 + _rnd.NextDouble() * 1.8;
        double r0 = Math.Min(w, h) * 0.16;
        p.X = w * 0.5 + Math.Cos(a) * r0; p.Y = h * 0.46 + Math.Sin(a) * r0;
        p.Vx = Math.Cos(a) * sp; p.Vy = Math.Sin(a) * sp; p.Life = 0.5 + _rnd.NextDouble() * 0.5; p.R = 1 + _rnd.NextDouble() * 1.6;
    }

    private void ResetBubble(ref P p, double w, double h)
    {
        // salen de las cúpulas de la ciudad
        double[] vents = { 0.18, 0.47, 0.74 };
        p.X = w * vents[_rnd.Next(vents.Length)] + (_rnd.NextDouble() - 0.5) * 20;
        p.Y = h * (0.66 + _rnd.NextDouble() * 0.08);
        p.Vy = 0.6 + _rnd.NextDouble() * 0.9; p.R = 1.5 + _rnd.NextDouble() * 3.5; p.Phase = -1;
    }

    private void EnsureParticles(string deco, double w, double h)
    {
        if (_pDeco == deco && _p.Length > 0) return;
        _pDeco = deco;
        int n = deco switch { "djlaser" => 7, "djvinyl" => 22, "djpulse" => 70, "abyss" => 70, "biolum" => 82, _ => 0 };
        _p = new P[n];
        for (int i = 0; i < n; i++)
        {
            ref var p = ref _p[i];
            switch (deco)
            {
                case "djlaser": p = new P { X = _rnd.NextDouble() * w, Y = h * (0.2 + _rnd.NextDouble() * 0.6), R = 120 + _rnd.NextDouble() * 200, Vx = 0.15 + _rnd.NextDouble() * 0.3 }; break;
                case "djvinyl": p = new P { X = _rnd.NextDouble() * w, Y = _rnd.NextDouble() * h, R = 1 + _rnd.NextDouble() * 2, Vy = 0.2 + _rnd.NextDouble() * 0.5, Phase = _rnd.NextDouble() * 6.28 }; break;
                case "djpulse": SpawnSpark(ref p, w, h); p.Life = _rnd.NextDouble(); break;
                case "abyss":
                    if (i < 18) ResetBubble(ref p, w, h);
                    else p = new P { X = _rnd.NextDouble() * w, Y = _rnd.NextDouble() * h, R = 0.8 + _rnd.NextDouble() * 1.4, Vy = 0.1 + _rnd.NextDouble() * 0.25, Phase = _rnd.NextDouble() * 6.28 };
                    break;
                case "biolum":
                    p = i < 7
                        ? new P { X = w * (0.08 + 0.85 * _rnd.NextDouble()), Y = _rnd.NextDouble() * h, R = 16 + _rnd.NextDouble() * 22, Phase = _rnd.NextDouble() * 6.28, Life = i % 3 }
                        : new P { X = _rnd.NextDouble() * w, Y = _rnd.NextDouble() * h, R = 0.8 + _rnd.NextDouble() * 1.6, Vx = 0.05 + _rnd.NextDouble() * 0.2, Phase = _rnd.NextDouble() * 6.28 };
                    break;
            }
        }
    }

    // ------------------------------------------------------------ dibujo
    public void Draw(DrawingContext dc, string deco, double w, double h)
    {
        if (w < 40 || h < 40) return;
        if (_static is null || _staticKey != (deco, w, h))
        {
            _staticKey = (deco, w, h);
            _windows.Clear();
            _static = new DrawingGroup();
            using (var sdc = _static.Open())
                switch (deco)
                {
                    case "djlaser": StaticLaser(sdc, w, h); break;
                    case "djvinyl": StaticVinyl(sdc, w, h); break;
                    case "djpulse": StaticPulse(sdc, w, h); break;
                    case "abyss": StaticAbyss(sdc, w, h); break;
                    case "biolum": StaticBiolum(sdc, w, h); break;
                }
            _static.Freeze();
        }
        if (_p.Length == 0) Step(deco, w, h);
        dc.DrawDrawing(_static);
        switch (deco)
        {
            case "djlaser": DrawLaser(dc, w, h); break;
            case "djvinyl": DrawVinyl(dc, w, h); break;
            case "djpulse": DrawPulse(dc, w, h); break;
            case "abyss": DrawAbyss(dc, w, h); break;
            case "biolum": DrawBiolum(dc, w, h); break;
        }
    }

    private static LinearGradientBrush Vertical(params (string Hex, double At)[] stops)
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        foreach (var (hex, at) in stops) b.GradientStops.Add(new GradientStop(C(hex), at));
        b.Freeze();
        return b;
    }

    /// <summary>Barras de espectro tenues abajo (compartido por las variantes de DJ Neón).</summary>
    private void DrawFloorSpectrum(DrawingContext dc, double w, double h, Color c, double height)
    {
        int n = _spec.Length;
        double bw = w / n;
        var brush = S(c, 42);
        for (int i = 0; i < n; i++)
        {
            double bh = _spec[i] * h * height;
            dc.DrawRectangle(brush, null, new Rect(i * bw + 1, h - bh, Math.Max(1, bw - 2), bh));
        }
    }

    // ============================================================ DJ Neón Láser
    private static readonly (Color A, Color B)[] LaserPalettes =
    {
        (C("#39FF8C"), C("#FF3CCB")), (C("#3CD6FF"), C("#FF3CCB")), (C("#39FF8C"), C("#3CD6FF")),
    };

    private static void StaticLaser(DrawingContext dc, double w, double h)
    {
        dc.DrawRectangle(Vertical(("#04010C", 0), ("#0A0220", 0.6), ("#14052E", 1)), null, new Rect(0, 0, w, h));
        // estructura de luces arriba
        dc.DrawRectangle(new SolidColorBrush(C("#1B1A26")), null, new Rect(0, h * 0.03, w, 7));
        dc.DrawRectangle(new SolidColorBrush(C("#2C2B3A")), null, new Rect(0, h * 0.03, w, 1.5));
        foreach (double fx in new[] { 0.28, 0.72 })
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(C("#0E0D16")), new Pen(new SolidColorBrush(C("#3A3950")), 1), new Rect(w * fx - 13, h * 0.03 + 4, 26, 14), 3, 3);
            dc.DrawEllipse(new SolidColorBrush(C("#5A5A78")), null, new Point(w * fx, h * 0.03 + 16), 4, 4);
        }
        // reflejo del piso
        dc.DrawRectangle(new LinearGradientBrush(Color.FromArgb(0, 40, 10, 80), Color.FromArgb(90, 40, 10, 80), 90), null, new Rect(0, h * 0.82, w, h * 0.18));
    }

    private void DrawLaser(DrawingContext dc, double w, double h)
    {
        // humo
        foreach (var p in _p)
            dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(16, 150, 90, 255), Color.FromArgb(0, 150, 90, 255)), null, new Point(p.X, p.Y), p.R, p.R * 0.45);

        var pal = LaserPalettes[(int)(_t / 8) % LaserPalettes.Length];
        double len = h * 1.35;
        double open = 0.55 + 0.45 * Math.Sin(_t * 0.9);
        for (int e = 0; e < 2; e++)
        {
            var origin = new Point(w * (e == 0 ? 0.28 : 0.72), h * 0.03 + 16);
            var col = e == 0 ? pal.A : pal.B;
            double center = Math.Sin(_t * 0.6 + e * 2.1) * 0.5;
            for (int k = 0; k < 7; k++)
            {
                double a = center + (k - 3) * 0.12 * open;
                var dir = new Vector(Math.Sin(a), Math.Cos(a));
                var perp = new Vector(-dir.Y, dir.X);
                var end = origin + dir * len;
                double spread = 1.5 + w * 0.004;
                var g = new StreamGeometry();
                using (var ctx = g.Open())
                {
                    ctx.BeginFigure(origin + perp * 0.6, true, true);
                    ctx.LineTo(end + perp * spread, false, false);
                    ctx.LineTo(end - perp * spread, false, false);
                    ctx.LineTo(origin - perp * 0.6, false, false);
                }
                g.Freeze();
                byte alpha = Clamp(120 + 110 * _kick);
                var brush = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = origin, EndPoint = end };
                brush.GradientStops.Add(new GradientStop(A(col, alpha), 0));
                brush.GradientStops.Add(new GradientStop(A(col, (byte)(alpha / 3)), 0.45));
                brush.GradientStops.Add(new GradientStop(A(col, 0), 1));
                brush.Freeze();
                dc.DrawGeometry(brush, null, g);
            }
            // destello en el emisor
            dc.DrawEllipse(new RadialGradientBrush(A(col, Clamp(160 + 90 * _kick)), A(col, 0)), null, origin, 18, 18);
        }
        DrawFloorSpectrum(dc, w, h, pal.B, 0.16);
    }

    // ============================================================ DJ Neón Vinilo
    private static (Point L, Point R, double r) VinylLayout(double w, double h)
    {
        double r = Math.Min(w * 0.14, h * 0.17);
        return (new Point(w * 0.24, h * 0.79), new Point(w * 0.76, h * 0.79), r);
    }

    private static void StaticVinyl(DrawingContext dc, double w, double h)
    {
        var bg = new RadialGradientBrush(C("#2A1240"), C("#07030D")) { Center = new Point(0.5, 0.35), GradientOrigin = new Point(0.5, 0.35), RadiusX = 0.8, RadiusY = 0.8 };
        dc.DrawRectangle(bg, null, new Rect(0, 0, w, h));
        var (pl, pr, r) = VinylLayout(w, h);
        // mesa
        var table = new Rect(w * 0.03, pl.Y - r * 1.45, w * 0.94, h - (pl.Y - r * 1.45) + 20);
        dc.DrawRoundedRectangle(Vertical(("#1E1729", 0), ("#0C0912", 1)), null, table, 14, 14);
        dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(70, 255, 181, 71)), 2), new Point(table.Left + 14, table.Top), new Point(table.Right - 14, table.Top));
        foreach (var c in new[] { pl, pr })
        {
            // cuerpo de la bandeja y plato metálico
            dc.DrawRoundedRectangle(new SolidColorBrush(C("#231C2E")), new Pen(new SolidColorBrush(C("#33293F")), 1), new Rect(c.X - r * 1.3, c.Y - r * 1.25, r * 2.6, r * 2.4), 10, 10);
            dc.DrawEllipse(new LinearGradientBrush(C("#8A8A96"), C("#3A3A44"), 45), null, c, r * 1.06, r * 1.06);
            for (int i = 0; i < 48; i++)   // puntos estroboscópicos del borde
            {
                double a = i * Math.PI * 2 / 48;
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(120, 220, 220, 230)), null, new Point(c.X + Math.Cos(a) * r * 1.03, c.Y + Math.Sin(a) * r * 1.03), 1.1, 1.1);
            }
            // disco con surcos y reflejos fijos de la luz
            dc.DrawEllipse(new SolidColorBrush(C("#0A0A0D")), null, c, r * 0.98, r * 0.98);
            var groove = new Pen(new SolidColorBrush(Color.FromArgb(34, 255, 255, 255)), 0.7);
            for (double k = 0.42; k < 0.96; k += 0.05) dc.DrawEllipse(null, groove, c, r * k, r * k);
            var sheen = new RadialGradientBrush(Color.FromArgb(45, 255, 255, 255), Color.FromArgb(0, 255, 255, 255));
            dc.DrawEllipse(sheen, null, new Point(c.X - r * 0.45, c.Y - r * 0.45), r * 0.35, r * 0.18);
            dc.DrawEllipse(sheen, null, new Point(c.X + r * 0.45, c.Y + r * 0.45), r * 0.35, r * 0.18);
        }
        // mezclador
        var mixer = new Rect(w * 0.5 - r * 0.8, pl.Y - r * 1.25, r * 1.6, r * 2.4);
        dc.DrawRoundedRectangle(new SolidColorBrush(C("#191424")), new Pen(new SolidColorBrush(C("#33293F")), 1), mixer, 8, 8);
        var knob = new SolidColorBrush(C("#3A3248"));
        for (int row = 0; row < 3; row++)
            for (int col = 0; col < 2; col++)
            {
                var kc = new Point(mixer.Left + mixer.Width * (0.3 + col * 0.4), mixer.Top + mixer.Height * (0.12 + row * 0.13));
                dc.DrawEllipse(knob, null, kc, r * 0.09, r * 0.09);
                dc.DrawLine(new Pen(new SolidColorBrush(C("#C9B8E0")), 1.2), kc, kc + new Vector(Math.Cos(row + col) * r * 0.08, -Math.Abs(Math.Sin(row + col)) * r * 0.08));
            }
        var slot = new Pen(new SolidColorBrush(C("#0A0810")), 3);
        dc.DrawLine(slot, new Point(mixer.Left + mixer.Width * 0.3, mixer.Top + mixer.Height * 0.52), new Point(mixer.Left + mixer.Width * 0.3, mixer.Top + mixer.Height * 0.78));
        dc.DrawLine(slot, new Point(mixer.Left + mixer.Width * 0.7, mixer.Top + mixer.Height * 0.52), new Point(mixer.Left + mixer.Width * 0.7, mixer.Top + mixer.Height * 0.78));
        dc.DrawLine(slot, new Point(mixer.Left + mixer.Width * 0.22, mixer.Top + mixer.Height * 0.9), new Point(mixer.Left + mixer.Width * 0.78, mixer.Top + mixer.Height * 0.9));
    }

    private static readonly Color VinylGold = C("#FFB547"), VinylPink = C("#FF4FA3"), VinylCyan = C("#4FC3FF");

    private void DrawVinyl(DrawingContext dc, double w, double h)
    {
        foreach (var p in _p) dc.DrawEllipse(S(VinylGold, Clamp(60 + 80 * Math.Sin(_t * 2 + p.Phase))), null, new Point(p.X, p.Y), p.R, p.R);
        var (pl, pr, r) = VinylLayout(w, h);
        double angle = _t * Math.PI * 2 * (100.0 / 3 / 60);   // 33⅓ vueltas por minuto
        int deck = 0;
        foreach (var c in new[] { pl, pr })
        {
            var col = deck == 0 ? VinylGold : VinylPink;
            // aro de luz que late con el bombo
            dc.DrawEllipse(null, new Pen(S(col, Clamp(70 + 150 * _kick)), 3), c, r * 1.12, r * 1.12);
            dc.DrawEllipse(new RadialGradientBrush(A(col, 0), A(col, Clamp(30 + 50 * _kick))) { RadiusX = 0.5, RadiusY = 0.5 }, null, c, r * 1.35, r * 1.35);
            // etiqueta que gira
            double a = angle * (deck == 0 ? 1 : 1.02) + deck;
            dc.DrawEllipse(S(col, 230), null, c, r * 0.34, r * 0.34);
            var rot = new RotateTransform(a * 180 / Math.PI, c.X, c.Y);
            dc.PushTransform(rot);
            dc.DrawRectangle(S(C("#1A0B2E"), 200), null, new Rect(c.X - r * 0.3, c.Y - r * 0.05, r * 0.6, r * 0.1));
            dc.DrawEllipse(Brushes.White, null, new Point(c.X + r * 0.85, c.Y), r * 0.025, r * 0.025);
            dc.Pop();
            dc.DrawEllipse(S(C("#D0D0D8"), 255), null, c, r * 0.03, r * 0.03);
            // brazo
            var pivot = new Point(c.X + r * 1.08, c.Y - r * 0.95);
            var stylus = new Point(c.X + r * 0.42, c.Y - r * 0.55);
            dc.DrawLine(new Pen(S(C("#C9C9D2"), 255), Math.Max(2, r * 0.035)), pivot, stylus);
            dc.DrawEllipse(S(C("#5A5A66"), 255), null, pivot, r * 0.09, r * 0.09);
            dc.DrawRectangle(S(C("#E0E0E8"), 255), null, new Rect(stylus.X - r * 0.05, stylus.Y - r * 0.03, r * 0.1, r * 0.08));
            deck++;
        }
        // vúmetros del mezclador y crossfader
        var mixer = new Rect(w * 0.5 - r * 0.8, pl.Y - r * 1.25, r * 1.6, r * 2.4);
        double left = _spec.Take(12).Average(), right = _spec.Skip(12).Take(16).Average() * 1.3;
        for (int ch = 0; ch < 2; ch++)
        {
            double lvl = Math.Clamp(ch == 0 ? left : right, 0, 1);
            double x = mixer.Left + mixer.Width * (ch == 0 ? 0.42 : 0.58) - 3;
            for (int s = 0; s < 12; s++)
            {
                bool lit = s < lvl * 12;
                var lc = s >= 10 ? C("#FF2B2B") : s >= 7 ? C("#FFE11A") : C("#2BFF5A");
                dc.DrawRectangle(S(lc, lit ? (byte)230 : (byte)40), null, new Rect(x, mixer.Top + mixer.Height * 0.78 - s * mixer.Height * 0.022, 6, mixer.Height * 0.016));
            }
        }
        double fx = mixer.Left + mixer.Width * (0.5 + Math.Sin(_t * 0.4) * 0.25);
        dc.DrawRoundedRectangle(S(C("#E8E0F0"), 255), null, new Rect(fx - 5, mixer.Top + mixer.Height * 0.9 - 7, 10, 14), 2, 2);
        // pared de luces detrás de la mesa
        DrawFloorSpectrum(dc, w, pl.Y - r * 1.45, VinylCyan, 0.22);
    }

    // ============================================================ DJ Neón Pulso
    private static readonly Color[] PulseStops = { C("#FF4CD2"), C("#8A5CFF"), C("#3CD6FF"), C("#FF4CD2") };
    private Brush[]? _pulseBrushes;

    private static void StaticPulse(DrawingContext dc, double w, double h)
    {
        var bg = new RadialGradientBrush(C("#160A2E"), C("#020106")) { Center = new Point(0.5, 0.46), GradientOrigin = new Point(0.5, 0.46), RadiusX = 0.75, RadiusY = 0.75 };
        dc.DrawRectangle(bg, null, new Rect(0, 0, w, h));
    }

    private void DrawPulse(DrawingContext dc, double w, double h)
    {
        const int n = 72;
        if (_pulseBrushes is null)
        {
            _pulseBrushes = new Brush[n];
            for (int i = 0; i < n; i++)
            {
                double f = i / (double)n * (PulseStops.Length - 1);
                int k = Math.Min((int)f, PulseStops.Length - 2);
                double u = f - k;
                Color a = PulseStops[k], b = PulseStops[k + 1];
                _pulseBrushes[i] = S(Color.FromRgb((byte)(a.R + (b.R - a.R) * u), (byte)(a.G + (b.G - a.G) * u), (byte)(a.B + (b.B - a.B) * u)), 220);
            }
        }
        var c = new Point(w * 0.5, h * 0.46);
        double R = Math.Min(w, h) * 0.15 * (1 + 0.07 * _kick);
        dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(Clamp(40 + 80 * _kick), 180, 80, 255), Color.FromArgb(0, 180, 80, 255)), null, c, R * 2.4, R * 2.4);
        // chispas
        foreach (var p in _p)
            dc.DrawEllipse(S(C("#F4E8FF"), Clamp(220 * p.Life)), null, new Point(p.X, p.Y), p.R, p.R);
        // barras en círculo (espejadas a izquierda y derecha)
        double thick = Math.Max(2, 2 * Math.PI * R / n * 0.55);
        for (int i = 0; i < n; i++)
        {
            int half = i < n / 2 ? i : n - 1 - i;
            double v = _spec[(int)(half / (double)(n / 2) * (_spec.Length - 1))];
            double a = -Math.PI / 2 + i * 2 * Math.PI / n;
            var dir = new Vector(Math.Cos(a), Math.Sin(a));
            double r0 = R * 1.08, len = R * (0.1 + 0.95 * v);
            dc.DrawLine(new Pen(_pulseBrushes[i], thick) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, c + dir * r0, c + dir * (r0 + len));
        }
        // aro y disco central con una luz que gira
        dc.DrawEllipse(new RadialGradientBrush(C("#1A0C33"), C("#07030F")), new Pen(S(C("#FF4CD2"), Clamp(150 + 100 * _kick)), 3), c, R, R);
        double sweep = _t * 1.4;
        var arc = new StreamGeometry();
        using (var ctx = arc.Open())
        {
            var p0 = c + new Vector(Math.Cos(sweep), Math.Sin(sweep)) * R * 0.78;
            var p1 = c + new Vector(Math.Cos(sweep + 1.3), Math.Sin(sweep + 1.3)) * R * 0.78;
            ctx.BeginFigure(p0, false, false);
            ctx.ArcTo(p1, new Size(R * 0.78, R * 0.78), 0, false, SweepDirection.Clockwise, true, false);
        }
        arc.Freeze();
        dc.DrawGeometry(null, new Pen(S(C("#3CD6FF"), 200), 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, arc);
        dc.DrawEllipse(S(C("#3CD6FF"), Clamp(120 + 120 * _kick)), null, c, R * 0.12, R * 0.12);
        // onda abajo
        var wave = new StreamGeometry();
        using (var ctx = wave.Open())
        {
            double mid = h * 0.88;
            ctx.BeginFigure(new Point(0, mid), false, false);
            for (double x = 0; x <= w; x += 6)
                ctx.LineTo(new Point(x, mid + Math.Sin(x * 0.04 + _t * 4) * (10 + 18 * _kick) * Math.Sin(x / w * Math.PI)), true, true);
        }
        wave.Freeze();
        dc.DrawGeometry(null, new Pen(S(C("#8A5CFF"), 90), 2), wave);
    }

    // ============================================================ Ciudad Abisal (ciudad submarina original, con cúpulas)
    private static readonly Color Glass = C("#5FE3FF"), Lamp = C("#BFF6FF");

    private void StaticAbyss(DrawingContext dc, double w, double h)
    {
        dc.DrawRectangle(Vertical(("#0E5A73", 0), ("#073447", 0.32), ("#03192A", 0.68), ("#010B12", 1)), null, new Rect(0, 0, w, h));
        var rnd = new Random(20);
        double ground = h * 0.84;

        // ciudad lejana, apenas visible
        var far = new SolidColorBrush(Color.FromArgb(150, 6, 40, 56));
        for (double x = -20; x < w; x += 60 + rnd.NextDouble() * 80)
        {
            double tw = 10 + rnd.NextDouble() * 16, th = h * (0.08 + rnd.NextDouble() * 0.16);
            dc.DrawRoundedRectangle(far, null, new Rect(x, ground - th - h * 0.04, tw, th + 40), tw / 2, tw / 2);
            if (rnd.NextDouble() < 0.5) dc.DrawEllipse(far, null, new Point(x + 40, ground - h * 0.03), 40 + rnd.NextDouble() * 40, 24 + rnd.NextDouble() * 18);
        }

        // túneles de vidrio entre cúpulas
        var domes = new (double X, double Rx, double Ry)[] { (0.18, 0.11, 0.13), (0.47, 0.15, 0.18), (0.76, 0.10, 0.12), (0.93, 0.07, 0.08) };
        var tubePen = new Pen(new SolidColorBrush(A(Glass, 34)), 9);
        var tubeShine = new Pen(new SolidColorBrush(A(Glass, 80)), 1.2);
        for (int i = 0; i + 1 < domes.Length; i++)
        {
            var a = new Point(w * (domes[i].X + domes[i].Rx * 0.8), ground - h * domes[i].Ry * 0.35);
            var b = new Point(w * (domes[i + 1].X - domes[i + 1].Rx * 0.8), ground - h * domes[i + 1].Ry * 0.35);
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(a, false, false);
                ctx.BezierTo(new Point((a.X + b.X) / 2, a.Y - h * 0.08), new Point((a.X + b.X) / 2, b.Y - h * 0.08), b, true, false);
            }
            g.Freeze();
            dc.DrawGeometry(null, tubePen, g);
            dc.DrawGeometry(null, tubeShine, g);
        }

        // torres cápsula (redondeadas, con anillos)
        var towers = new (double X, double W, double H)[] { (0.09, 0.022, 0.30), (0.33, 0.028, 0.42), (0.39, 0.018, 0.26), (0.60, 0.024, 0.36), (0.86, 0.02, 0.28) };
        foreach (var (tx, twf, thf) in towers)
        {
            double tw = Math.Max(14, w * twf), th = h * thf;
            var rect = new Rect(w * tx - tw / 2, ground - th, tw, th + 6);
            dc.DrawRoundedRectangle(new LinearGradientBrush(C("#0B3448"), C("#04141E"), 0), new Pen(new SolidColorBrush(A(Glass, 70)), 1), rect, tw / 2, tw / 2);
            for (double y = rect.Top + tw; y < ground - 10; y += 26)
            {
                dc.DrawLine(new Pen(new SolidColorBrush(A(Glass, 45)), 1), new Point(rect.Left + 2, y), new Point(rect.Right - 2, y));
                for (double wx = rect.Left + 4; wx < rect.Right - 5; wx += 6)
                    if (rnd.NextDouble() < 0.55) _windows.Add((new Point(wx, y + 8), 3, 5));
            }
        }

        // cúpulas de vidrio con edificios adentro
        foreach (var (dx, rxf, ryf) in domes)
        {
            var c = new Point(w * dx, ground);
            double rx = w * rxf, ry = h * ryf;
            var clip = new EllipseGeometry(c, rx, ry);
            dc.PushClip(clip);
            for (double bx = c.X - rx * 0.8; bx < c.X + rx * 0.8; bx += 14 + rnd.NextDouble() * 10)
            {
                double bh = ry * (0.3 + rnd.NextDouble() * 0.55), bw = 10 + rnd.NextDouble() * 10;
                dc.DrawRectangle(new SolidColorBrush(C("#06222F")), null, new Rect(bx, ground - bh, bw, bh));
                for (double wy = ground - bh + 5; wy < ground - 4; wy += 7)
                    for (double wx = bx + 2; wx < bx + bw - 2; wx += 4)
                        if (rnd.NextDouble() < 0.4) _windows.Add((new Point(wx, wy), 2, 3));
            }
            dc.Pop();
            var glass = new RadialGradientBrush(A(Glass, 60), A(Glass, 12)) { GradientOrigin = new Point(0.35, 0.15), Center = new Point(0.45, 0.3), RadiusX = 0.7, RadiusY = 0.8 };
            var top = new StreamGeometry();
            using (var ctx = top.Open())
            {
                ctx.BeginFigure(new Point(c.X - rx, ground), true, true);
                ctx.ArcTo(new Point(c.X + rx, ground), new Size(rx, ry), 0, false, SweepDirection.Clockwise, true, false);
            }
            top.Freeze();
            dc.DrawGeometry(glass, new Pen(new SolidColorBrush(A(Glass, 110)), 1.4), top);
            var rib = new Pen(new SolidColorBrush(A(Glass, 40)), 1);
            foreach (double k in new[] { 0.35, 0.7 })
            {
                var g = new StreamGeometry();
                using (var ctx = g.Open())
                {
                    ctx.BeginFigure(new Point(c.X - rx * k, ground), false, false);
                    ctx.ArcTo(new Point(c.X + rx * k, ground), new Size(rx * k, ry), 0, false, SweepDirection.Clockwise, true, false);
                }
                g.Freeze();
                dc.DrawGeometry(null, rib, g);
            }
            dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(70, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)), null, new Point(c.X - rx * 0.4, ground - ry * 0.7), rx * 0.25, ry * 0.12);
        }

        // lecho marino con rocas y algas
        var bed = new StreamGeometry();
        using (var ctx = bed.Open())
        {
            ctx.BeginFigure(new Point(0, ground + 4), true, true);
            for (double x = 0; x <= w; x += w / 12)
                ctx.QuadraticBezierTo(new Point(x + w / 24, ground - 6 + rnd.NextDouble() * 14), new Point(x + w / 12, ground + rnd.NextDouble() * 8), true, true);
            ctx.LineTo(new Point(w, h), true, true);
            ctx.LineTo(new Point(0, h), true, true);
        }
        bed.Freeze();
        dc.DrawGeometry(Vertical(("#03161F", 0), ("#010709", 1)), null, bed);
        var weed = new Pen(new SolidColorBrush(Color.FromArgb(150, 8, 60, 50)), 4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        for (int i = 0; i < 26; i++)
        {
            double x = rnd.NextDouble() * w, hh = 20 + rnd.NextDouble() * 50;
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(x, ground + 6), false, false);
                ctx.BezierTo(new Point(x - 8, ground - hh * 0.4), new Point(x + 8, ground - hh * 0.7), new Point(x - 3, ground - hh), true, false);
            }
            g.Freeze();
            dc.DrawGeometry(null, weed, g);
        }
        // ventanas encendidas (las que titilan se dibujan aparte)
        var lit = new SolidColorBrush(A(Lamp, 170));
        lit.Freeze();
        for (int i = 0; i < _windows.Count; i++)
            if (i % 7 != 0) dc.DrawRectangle(lit, null, new Rect(_windows[i].P, new Size(_windows[i].W, _windows[i].H)));
    }

    private void DrawAbyss(DrawingContext dc, double w, double h)
    {
        // rayos de luz desde la superficie
        for (int i = 0; i < 6; i++)
        {
            double x = w * (0.1 + i * 0.16) + Math.Sin(_t * 0.2 + i) * 30;
            byte a = Clamp(18 + 14 * Math.Sin(_t * 0.7 + i * 1.7));
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(x - 12, 0), true, true);
                ctx.LineTo(new Point(x + 12, 0), false, false);
                ctx.LineTo(new Point(x + 90 + i * 8, h * 0.75), false, false);
                ctx.LineTo(new Point(x + 10, h * 0.75), false, false);
            }
            g.Freeze();
            var b = new LinearGradientBrush(Color.FromArgb(a, 200, 245, 255), Color.FromArgb(0, 200, 245, 255), 90);
            b.Freeze();
            dc.DrawGeometry(b, null, g);
        }
        // ondas de luz arriba
        for (int k = 0; k < 3; k++)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                double y0 = h * (0.03 + k * 0.025);
                ctx.BeginFigure(new Point(0, y0), false, false);
                for (double x = 0; x <= w; x += 14) ctx.LineTo(new Point(x, y0 + Math.Sin(x * 0.02 + _t * (0.9 + k * 0.3)) * 4), true, true);
            }
            g.Freeze();
            dc.DrawGeometry(null, new Pen(S(C("#BFF6FF"), (byte)(40 - k * 10)), 1.5), g);
        }
        // ventanas que titilan
        for (int i = 0; i < _windows.Count; i += 7)
        {
            double f = 0.5 + 0.5 * Math.Sin(_t * (0.6 + (i % 5) * 0.3) + i);
            dc.DrawRectangle(S(Lamp, Clamp(40 + 170 * f)), null, new Rect(_windows[i].P, new Size(_windows[i].W, _windows[i].H)));
        }
        // baliza en la torre más alta
        var beacon = new Point(w * 0.33, h * 0.84 - h * 0.42 - 6);
        double on = Math.Max(0, Math.Sin(_t * 2.6));
        dc.DrawEllipse(new RadialGradientBrush(A(C("#7CFFEA"), Clamp(220 * on)), A(C("#7CFFEA"), 0)), null, beacon, 16, 16);
        dc.DrawEllipse(S(C("#E8FFFB"), Clamp(80 + 175 * on)), null, beacon, 2.5, 2.5);

        // cardumen que cruza de derecha a izquierda
        double scale = Math.Clamp(w / 1400, 0.7, 1.4);
        double span = w + 500 * scale;
        double sx = w + 250 * scale - (_t * 26 * scale) % span;
        double sy = h * 0.32 + Math.Sin(_t * 0.35) * h * 0.05;
        var fishBrush = S(C("#A8E6F0"), 150);
        for (int i = 0; i < 16; i++)
        {
            double fx = sx + ((i * 37) % 90) * scale + Math.Sin(_t * 2 + i) * 4;
            double fy = sy + ((i * 53) % 60 - 30) * scale + Math.Cos(_t * 1.5 + i) * 3;
            double fl = 7 * scale;
            dc.DrawEllipse(fishBrush, null, new Point(fx, fy), fl, fl * 0.38);
            var tail = new StreamGeometry();
            using (var ctx = tail.Open())
            {
                ctx.BeginFigure(new Point(fx + fl * 0.8, fy), true, true);
                ctx.LineTo(new Point(fx + fl * 1.6, fy - fl * 0.45 + Math.Sin(_t * 8 + i) * 1.2), false, false);
                ctx.LineTo(new Point(fx + fl * 1.6, fy + fl * 0.45 + Math.Sin(_t * 8 + i) * 1.2), false, false);
            }
            tail.Freeze();
            dc.DrawGeometry(fishBrush, null, tail);
        }

        // submarino de exploración con su foco
        double s = scale;
        var sub = new Point(_subX, h * 0.45 + Math.Sin(_t * 0.5) * 6);
        var cone = new StreamGeometry();
        using (var ctx = cone.Open())
        {
            ctx.BeginFigure(new Point(sub.X + 38 * s, sub.Y + 2 * s), true, true);
            ctx.LineTo(new Point(sub.X + 260 * s, sub.Y - 40 * s), false, false);
            ctx.LineTo(new Point(sub.X + 260 * s, sub.Y + 70 * s), false, false);
        }
        cone.Freeze();
        var coneBrush = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(sub.X + 38 * s, sub.Y), EndPoint = new Point(sub.X + 260 * s, sub.Y) };
        coneBrush.GradientStops.Add(new GradientStop(Color.FromArgb(70, 230, 250, 255), 0));
        coneBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 230, 250, 255), 1));
        coneBrush.Freeze();
        dc.DrawGeometry(coneBrush, null, cone);
        var hull = new LinearGradientBrush(C("#E0B23A"), C("#7A5A12"), 90);   // casco amarillo de exploración
        hull.Freeze();
        dc.DrawRoundedRectangle(S(C("#2A3A44"), 255), null, new Rect(sub.X - 6 * s, sub.Y - 22 * s, 22 * s, 12 * s), 3 * s, 3 * s);
        dc.DrawEllipse(hull, new Pen(S(C("#3A2A06"), 255), 1), sub, 40 * s, 13 * s);
        foreach (double px in new[] { -14.0, 0, 14 })
            dc.DrawEllipse(S(C("#BFF6FF"), 220), new Pen(S(C("#3A2A06"), 255), 1), new Point(sub.X + px * s, sub.Y), 3.4 * s, 3.4 * s);
        // hélice
        double pa = _t * 12;
        var prop = new Point(sub.X - 42 * s, sub.Y);
        dc.DrawLine(new Pen(S(C("#C9C9D2"), 230), 2), prop + new Vector(0, Math.Sin(pa) * 7 * s), prop - new Vector(0, Math.Sin(pa) * 7 * s));
        dc.DrawEllipse(S(C("#FF5C5C"), Clamp(120 + 120 * Math.Max(0, Math.Sin(_t * 3)))), null, new Point(sub.X, sub.Y - 23 * s), 2, 2);

        // burbujas y nieve marina
        foreach (var p in _p)
        {
            if (p.Phase < 0) dc.DrawEllipse(null, new Pen(S(C("#CFF8FF"), 120), 1), new Point(p.X, p.Y), p.R, p.R);
            else dc.DrawEllipse(S(C("#D9F4FA"), 90), null, new Point(p.X, p.Y), p.R, p.R);
        }
    }

    // ============================================================ Fosa Bioluminiscente
    private static readonly Color[] JellyColors = { C("#4CE8FF"), C("#FF5CD6"), C("#A47CFF") };

    private static void StaticBiolum(DrawingContext dc, double w, double h)
    {
        dc.DrawRectangle(Vertical(("#04182A", 0), ("#020A14", 0.45), ("#000306", 1)), null, new Rect(0, 0, w, h));
        dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(30, 40, 200, 220), Color.FromArgb(0, 40, 200, 220)), null, new Point(w * 0.5, h), w * 0.6, h * 0.25);
        var rnd = new Random(31);
        var rock = new StreamGeometry();
        using (var ctx = rock.Open())
        {
            ctx.BeginFigure(new Point(0, h * 0.9), true, true);
            for (double x = 0; x <= w; x += w / 9)
                ctx.QuadraticBezierTo(new Point(x + w / 18, h * (0.84 + rnd.NextDouble() * 0.06)), new Point(x + w / 9, h * (0.88 + rnd.NextDouble() * 0.05)), true, true);
            ctx.LineTo(new Point(w, h), true, true);
            ctx.LineTo(new Point(0, h), true, true);
        }
        rock.Freeze();
        dc.DrawGeometry(new SolidColorBrush(C("#01070C")), null, rock);
    }

    private void DrawBiolum(DrawingContext dc, double w, double h)
    {
        // algas que se mecen
        for (int i = 0; i < 8; i++)
        {
            double x = w * (0.04 + i * 0.13), height = h * (0.22 + (i % 3) * 0.08);
            double sway = Math.Sin(_t * 0.8 + i) * 18;
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(x, h), false, false);
                ctx.BezierTo(new Point(x + sway * 0.3, h - height * 0.35), new Point(x - sway * 0.6, h - height * 0.7), new Point(x + sway, h - height), true, false);
            }
            g.Freeze();
            dc.DrawGeometry(null, new Pen(S(C("#05261C"), 220), 9) { EndLineCap = PenLineCap.Round }, g);
            dc.DrawGeometry(null, new Pen(S(C("#3CFFB0"), 40), 2), g);
        }
        // plancton que titila
        foreach (var p in _p)
            if (p.R <= 6) dc.DrawEllipse(S(C("#7CFFE8"), Clamp(30 + 170 * Math.Max(0, Math.Sin(_t * 1.7 + p.Phase)))), null, new Point(p.X, p.Y), p.R, p.R);

        // manta raya que planea
        double s = Math.Clamp(w / 1400, 0.7, 1.4);
        double mx = _mantaX, my = h * 0.3 + Math.Sin(_t * 0.4) * 20;
        double flap = 0.8 + 0.2 * Math.Sin(_t * 1.6);
        var manta = new StreamGeometry();
        using (var ctx = manta.Open())
        {
            ctx.BeginFigure(new Point(mx + 46 * s, my), true, true);
            ctx.BezierTo(new Point(mx + 30 * s, my - 30 * s * flap), new Point(mx + 5 * s, my - 70 * s * flap), new Point(mx - 18 * s, my - 78 * s * flap), true, true);
            ctx.BezierTo(new Point(mx - 20 * s, my - 40 * s * flap), new Point(mx - 38 * s, my - 10 * s), new Point(mx - 46 * s, my), true, true);
            ctx.BezierTo(new Point(mx - 38 * s, my + 10 * s), new Point(mx - 20 * s, my + 40 * s * flap), new Point(mx - 18 * s, my + 78 * s * flap), true, true);
            ctx.BezierTo(new Point(mx + 5 * s, my + 70 * s * flap), new Point(mx + 30 * s, my + 30 * s * flap), new Point(mx + 46 * s, my), true, true);
        }
        manta.Freeze();
        dc.DrawGeometry(S(C("#061520"), 235), new Pen(S(C("#4CE8FF"), 70), 1.2), manta);
        dc.DrawLine(new Pen(S(C("#061520"), 235), 2 * s), new Point(mx - 46 * s, my), new Point(mx - 120 * s, my + 6 * s));

        // medusas que laten y suben
        foreach (var p in _p)
        {
            if (p.R <= 6) continue;
            var col = JellyColors[(int)p.Life % JellyColors.Length];
            double pulse = Math.Sin(_t * 2.2 + p.Phase);
            double bw = p.R * (1 + 0.12 * pulse), bh = p.R * (0.95 - 0.12 * pulse);
            var top = new Point(p.X, p.Y);
            dc.DrawEllipse(new RadialGradientBrush(A(col, 60), A(col, 0)), null, new Point(p.X, p.Y + bh * 0.3), bw * 2.2, bw * 2.2);
            // tentáculos ondulantes
            var tp = new Pen(S(col, 95), 1.2);
            for (int k = 0; k < 5; k++)
            {
                double x0 = p.X - bw * 0.7 + k * bw * 0.35;
                var g = new StreamGeometry();
                using (var ctx = g.Open())
                {
                    ctx.BeginFigure(new Point(x0, p.Y + bh * 0.05), false, false);
                    for (double d = 0; d <= p.R * 2.6; d += 4)
                        ctx.LineTo(new Point(x0 + Math.Sin(d * 0.09 + _t * 3 + k + p.Phase) * 4, p.Y + bh * 0.05 + d), true, true);
                }
                g.Freeze();
                dc.DrawGeometry(null, tp, g);
            }
            // campana
            var bell = new StreamGeometry();
            using (var ctx = bell.Open())
            {
                ctx.BeginFigure(new Point(p.X - bw, p.Y + bh * 0.1), true, true);
                ctx.BezierTo(new Point(p.X - bw, p.Y - bh * 1.1), new Point(p.X + bw, p.Y - bh * 1.1), new Point(p.X + bw, p.Y + bh * 0.1), true, true);
                ctx.QuadraticBezierTo(new Point(p.X, p.Y - bh * 0.15), new Point(p.X - bw, p.Y + bh * 0.1), true, true);
            }
            bell.Freeze();
            var fill = new RadialGradientBrush(A(col, 170), A(col, 25)) { GradientOrigin = new Point(0.5, 0.3), Center = new Point(0.5, 0.4) };
            fill.Freeze();
            dc.DrawGeometry(fill, new Pen(S(col, 210), 1.3), bell);
            dc.DrawEllipse(S(Colors.White, 90), null, new Point(top.X - bw * 0.3, top.Y - bh * 0.55), bw * 0.18, bh * 0.1);
        }
    }
}
