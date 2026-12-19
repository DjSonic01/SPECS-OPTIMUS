using System.Windows;
using System.Windows.Media;

namespace Specs.Controls;

/// <summary>
/// Fondos animados de las skins «Escritorio Clásico XP» y «Frutiger Aero» (acuático, naturaleza y aurora).
/// Todo se dibuja con formas vectoriales propias (no se usan imágenes de terceros): las partes fijas se arman
/// una sola vez por tamaño y en cada cuadro sólo se dibuja lo que se mueve.
/// </summary>
public sealed class AeroScenes
{
    private readonly Random _rnd = new(2007);
    private double _t;                                   // tiempo de animación (segundos)
    private DrawingGroup? _static;
    private (string deco, double w, double h) _staticKey;

    private struct Particle { public double X, Y, R, Speed, Drift, Phase; }
    private Particle[] _p = Array.Empty<Particle>();
    private string _pDeco = "";

    private static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
    private static Color A(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);
    private static T Frozen<T>(T f) where T : Freezable { f.Freeze(); return f; }

    // Pinceles compartidos (se adaptan al tamaño de cada figura)
    private static readonly Brush Bubble = Frozen(new RadialGradientBrush
    {
        GradientOrigin = new Point(0.35, 0.3),
        GradientStops = { new GradientStop(Color.FromArgb(20, 255, 255, 255), 0), new GradientStop(Color.FromArgb(35, 210, 245, 255), 0.7), new GradientStop(Color.FromArgb(170, 255, 255, 255), 1) },
    });
    private static readonly Brush Shine = Frozen(new RadialGradientBrush(Color.FromArgb(210, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)));
    private static readonly Brush CloudPuff = Frozen(new RadialGradientBrush
    {
        GradientStops = { new GradientStop(Color.FromArgb(235, 255, 255, 255), 0), new GradientStop(Color.FromArgb(200, 255, 255, 255), 0.55), new GradientStop(Color.FromArgb(0, 255, 255, 255), 1) },
    });
    private static readonly Brush Orb = Frozen(new RadialGradientBrush
    {
        GradientStops = { new GradientStop(Color.FromArgb(200, 255, 255, 235), 0), new GradientStop(Color.FromArgb(70, 210, 255, 170), 0.45), new GradientStop(Color.FromArgb(0, 200, 255, 160), 1) },
    });
    private static readonly Brush NatureSky = Frozen(new LinearGradientBrush
    {
        StartPoint = new Point(0, 0), EndPoint = new Point(0, 1),
        GradientStops = { new GradientStop(C("#2E9BEB"), 0), new GradientStop(C("#9AD6FA"), 0.45), new GradientStop(C("#EAF9FF"), 0.62) },
    });
    private static readonly Brush Star = Frozen(new RadialGradientBrush(Color.FromArgb(255, 235, 255, 255), Color.FromArgb(0, 160, 230, 255)));

    public void Step(string deco, double w, double h)
    {
        if (w < 40 || h < 40) return;   // todavía sin tamaño: no repartir partículas en un área vacía
        _t += 0.05;
        EnsureParticles(deco, w, h);
        for (int i = 0; i < _p.Length; i++)
        {
            ref var p = ref _p[i];
            switch (deco)
            {
                case "xp":                                 // nubes que viajan de izquierda a derecha
                    p.X += p.Speed;
                    if (p.X - p.R * 3 > w) { p.X = -p.R * 3; p.Y = h * (0.06 + _rnd.NextDouble() * 0.3); }
                    break;
                case "aerowater":                          // burbujas que suben
                case "aeroaurora":
                    p.Y -= p.Speed;
                    p.X += Math.Sin(_t * 1.3 + p.Phase) * p.Drift;
                    if (p.Y + p.R < 0) { p.Y = h + p.R + _rnd.NextDouble() * 60; p.X = _rnd.NextDouble() * w; }
                    break;
                case "aeronature":                         // luces que flotan
                    p.Y -= p.Speed * 0.5;
                    p.X += Math.Sin(_t * 0.7 + p.Phase) * p.Drift;
                    if (p.Y + p.R < h * 0.15) { p.Y = h + p.R; p.X = _rnd.NextDouble() * w; }
                    break;
            }
        }
    }

    private void EnsureParticles(string deco, double w, double h)
    {
        if (_pDeco == deco && _p.Length > 0) return;
        _pDeco = deco;
        int n = deco switch { "xp" => 7, "aerowater" => 30, "aeronature" => 22, "aeroaurora" => 14, _ => 0 };
        _p = new Particle[n];
        for (int i = 0; i < n; i++)
            _p[i] = deco switch
            {
                "xp" => new Particle { X = _rnd.NextDouble() * w, Y = h * (0.06 + _rnd.NextDouble() * 0.3), R = 28 + _rnd.NextDouble() * 34, Speed = 0.15 + _rnd.NextDouble() * 0.35 },
                "aeronature" => new Particle { X = _rnd.NextDouble() * w, Y = h * (0.2 + _rnd.NextDouble() * 0.8), R = 5 + _rnd.NextDouble() * 18, Speed = 0.3 + _rnd.NextDouble() * 0.7, Drift = 0.3 + _rnd.NextDouble() * 0.6, Phase = _rnd.NextDouble() * 6.28 },
                _ => new Particle { X = _rnd.NextDouble() * w, Y = _rnd.NextDouble() * h, R = 5 + Math.Pow(_rnd.NextDouble(), 2) * 32, Speed = 0.4 + _rnd.NextDouble() * 1.2, Drift = 0.2 + _rnd.NextDouble() * 0.6, Phase = _rnd.NextDouble() * 6.28 },
            };
    }

    public void Draw(DrawingContext dc, string deco, double w, double h)
    {
        if (w < 40 || h < 40) return;
        if (_static is null || _staticKey != (deco, w, h))
        {
            _staticKey = (deco, w, h);
            _static = new DrawingGroup();
            using (var sdc = _static.Open())
                switch (deco)
                {
                    case "xp": StaticXp(sdc, w, h); break;
                    case "aerowater": StaticWater(sdc, w, h); break;
                    case "aeronature": StaticNature(sdc, w, h); break;
                    case "aeroaurora": StaticAurora(sdc, w, h); break;
                }
            _static.Freeze();
        }
        if (_p.Length == 0) Step(deco, w, h);
        switch (deco)
        {
            case "xp": dc.DrawDrawing(_static); DrawClouds(dc); break;
            case "aerowater": dc.DrawDrawing(_static); DrawRays(dc, w, h, new Point(w * 0.82, -h * 0.05), Color.FromArgb(26, 255, 255, 255), 9, 0.08); DrawWaves(dc, w, h); DrawBubbles(dc); break;
            case "aeronature": dc.DrawRectangle(NatureSky, null, new Rect(0, 0, w, h)); DrawRays(dc, w, h, new Point(w * 0.12, h * 0.08), Color.FromArgb(34, 255, 255, 230), 14, 0.04, behind: true); dc.DrawDrawing(_static); DrawOrbs(dc); break;
            case "aeroaurora": dc.DrawDrawing(_static); DrawAurora(dc, w, h); DrawStars(dc, w, h); DrawBubbles(dc, 0.6); break;
        }
    }

    // ------------------------------------------------------------ Clásico XP: cielo, colinas y nubes
    private static void StaticXp(DrawingContext dc, double w, double h)
    {
        var sky = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        sky.GradientStops.Add(new GradientStop(C("#1A56C8"), 0));
        sky.GradientStops.Add(new GradientStop(C("#4D8FE6"), 0.35));
        sky.GradientStops.Add(new GradientStop(C("#A9D3F7"), 0.62));
        dc.DrawRectangle(sky, null, new Rect(0, 0, w, h));
        // colina del fondo
        var back = new StreamGeometry();
        using (var g = back.Open())
        {
            g.BeginFigure(new Point(0, h * 0.70), true, true);
            g.BezierTo(new Point(w * 0.25, h * 0.55), new Point(w * 0.55, h * 0.58), new Point(w * 0.78, h * 0.64), true, true);
            g.BezierTo(new Point(w * 0.9, h * 0.67), new Point(w * 0.97, h * 0.63), new Point(w, h * 0.62), true, true);
            g.LineTo(new Point(w, h), true, true); g.LineTo(new Point(0, h), true, true);
        }
        dc.DrawGeometry(new LinearGradientBrush(C("#86C94F"), C("#3E8A1F"), 90), null, back);
        // colina principal, suave y redondeada
        var front = new StreamGeometry();
        using (var g = front.Open())
        {
            g.BeginFigure(new Point(0, h * 0.82), true, true);
            g.BezierTo(new Point(w * 0.18, h * 0.66), new Point(w * 0.42, h * 0.60), new Point(w * 0.62, h * 0.70), true, true);
            g.BezierTo(new Point(w * 0.8, h * 0.79), new Point(w * 0.92, h * 0.74), new Point(w, h * 0.72), true, true);
            g.LineTo(new Point(w, h), true, true); g.LineTo(new Point(0, h), true, true);
        }
        var grass = new LinearGradientBrush { StartPoint = new Point(0.3, 0), EndPoint = new Point(0.5, 1) };
        grass.GradientStops.Add(new GradientStop(C("#6FC23A"), 0));
        grass.GradientStops.Add(new GradientStop(C("#4AA126"), 0.45));
        grass.GradientStops.Add(new GradientStop(C("#2B6E12"), 1));
        dc.DrawGeometry(grass, null, front);
        // brillo del sol sobre la loma
        dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(70, 230, 255, 150), Color.FromArgb(0, 230, 255, 150)), null, new Point(w * 0.42, h * 0.66), w * 0.28, h * 0.08);
    }

    private void DrawClouds(DrawingContext dc)
    {
        foreach (var c in _p)
        {
            double r = c.R;
            dc.DrawEllipse(CloudPuff, null, new Point(c.X, c.Y), r * 1.6, r * 0.75);
            dc.DrawEllipse(CloudPuff, null, new Point(c.X - r * 1.1, c.Y + r * 0.2), r * 1.1, r * 0.55);
            dc.DrawEllipse(CloudPuff, null, new Point(c.X + r * 1.2, c.Y + r * 0.15), r * 1.2, r * 0.6);
            dc.DrawEllipse(CloudPuff, null, new Point(c.X + r * 0.2, c.Y - r * 0.35), r * 0.9, r * 0.6);
        }
    }

    // ------------------------------------------------------------ Frutiger Aero acuático
    private static void StaticWater(DrawingContext dc, double w, double h)
    {
        var bg = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        bg.GradientStops.Add(new GradientStop(C("#F0FCFF"), 0));
        bg.GradientStops.Add(new GradientStop(C("#9BE2F8"), 0.32));
        bg.GradientStops.Add(new GradientStop(C("#2DAFE3"), 0.66));
        bg.GradientStops.Add(new GradientStop(C("#0A68A8"), 1));
        dc.DrawRectangle(bg, null, new Rect(0, 0, w, h));
        // sol y destellos de lente
        dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(230, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)), null, new Point(w * 0.82, h * 0.02), w * 0.25, w * 0.25);
        var flare = new SolidColorBrush(Color.FromArgb(28, 255, 255, 255));
        dc.DrawEllipse(flare, null, new Point(w * 0.62, h * 0.22), 34, 34);
        dc.DrawEllipse(flare, null, new Point(w * 0.5, h * 0.33), 16, 16);
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)), 2), new Point(w * 0.38, h * 0.45), 60, 60);
        // superficie brillante del agua
        dc.DrawRectangle(new LinearGradientBrush(Color.FromArgb(90, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90), null, new Rect(0, h * 0.42, w, h * 0.12));
    }

    private void DrawWaves(DrawingContext dc, double w, double h)
    {
        for (int k = 0; k < 3; k++)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                double baseY = h * (0.44 + k * 0.035);
                ctx.BeginFigure(new Point(0, baseY), false, false);
                for (double x = 0; x <= w; x += 12)
                    ctx.LineTo(new Point(x, baseY + Math.Sin(x * 0.012 + _t * (1.1 + k * 0.3) + k) * (6 + k * 2)), true, true);
            }
            g.Freeze();
            dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb((byte)(90 - k * 20), 255, 255, 255)), 2 - k * 0.4), g);
        }
    }

    private void DrawRays(DrawingContext dc, double w, double h, Point o, Color col, int n, double speed, bool behind = false)
    {
        double len = Math.Max(w, h) * 1.4;
        var b = new SolidColorBrush(col);
        for (int i = 0; i < n; i++)
        {
            double a = i * Math.PI * 2 / n + _t * speed + Math.Sin(_t * 0.3 + i) * 0.03;
            double spread = 0.07;
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(o, true, true);
                ctx.LineTo(new Point(o.X + Math.Cos(a - spread) * len, o.Y + Math.Sin(a - spread) * len), false, false);
                ctx.LineTo(new Point(o.X + Math.Cos(a + spread) * len, o.Y + Math.Sin(a + spread) * len), false, false);
            }
            g.Freeze();
            dc.DrawGeometry(b, null, g);
        }
        if (behind) dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(220, 255, 255, 220), Color.FromArgb(0, 255, 255, 200)), null, o, 140, 140);
    }

    private void DrawBubbles(DrawingContext dc, double opacity = 1)
    {
        if (opacity < 1) dc.PushOpacity(opacity);
        foreach (var p in _p)
        {
            dc.DrawEllipse(Bubble, null, new Point(p.X, p.Y), p.R, p.R);
            dc.DrawEllipse(Shine, null, new Point(p.X - p.R * 0.35, p.Y - p.R * 0.4), p.R * 0.35, p.R * 0.22);
        }
        if (opacity < 1) dc.Pop();
    }

    // ------------------------------------------------------------ Frutiger Aero naturaleza
    private static void StaticNature(DrawingContext dc, double w, double h)
    {
        // (el cielo se dibuja aparte, antes de los rayos del sol, para que queden detrás de las colinas)
        var hill1 = new StreamGeometry();
        using (var g = hill1.Open())
        {
            g.BeginFigure(new Point(0, h * 0.68), true, true);
            g.BezierTo(new Point(w * 0.3, h * 0.52), new Point(w * 0.62, h * 0.6), new Point(w, h * 0.56), true, true);
            g.LineTo(new Point(w, h), true, true); g.LineTo(new Point(0, h), true, true);
        }
        dc.DrawGeometry(new LinearGradientBrush(C("#9BE06A"), C("#4CA82B"), 90), null, hill1);
        var hill2 = new StreamGeometry();
        using (var g = hill2.Open())
        {
            g.BeginFigure(new Point(0, h * 0.8), true, true);
            g.BezierTo(new Point(w * 0.35, h * 0.64), new Point(w * 0.7, h * 0.86), new Point(w, h * 0.72), true, true);
            g.LineTo(new Point(w, h), true, true); g.LineTo(new Point(0, h), true, true);
        }
        dc.DrawGeometry(new LinearGradientBrush(C("#74D13F"), C("#2C8A19"), 90), null, hill2);
        // reflejo brillante sobre la colina (el «brillo» típico de Frutiger Aero)
        var gloss = new StreamGeometry();
        using (var g = gloss.Open())
        {
            g.BeginFigure(new Point(0, h * 0.8), true, true);
            g.BezierTo(new Point(w * 0.35, h * 0.64), new Point(w * 0.7, h * 0.86), new Point(w, h * 0.72), true, true);
            g.LineTo(new Point(w, h * 0.78), true, true);
            g.BezierTo(new Point(w * 0.7, h * 0.92), new Point(w * 0.35, h * 0.7), new Point(0, h * 0.86), true, true);
        }
        dc.DrawGeometry(new LinearGradientBrush(Color.FromArgb(120, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90), null, gloss);
    }

    private void DrawOrbs(DrawingContext dc)
    {
        foreach (var p in _p)
        {
            double pulse = 0.75 + 0.25 * Math.Sin(_t * 1.5 + p.Phase);
            dc.DrawEllipse(Orb, null, new Point(p.X, p.Y), p.R * pulse, p.R * pulse);
        }
    }

    // ------------------------------------------------------------ Frutiger Aero aurora
    private static void StaticAurora(DrawingContext dc, double w, double h)
    {
        var bg = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        bg.GradientStops.Add(new GradientStop(C("#020E1C"), 0));
        bg.GradientStops.Add(new GradientStop(C("#062C49"), 0.55));
        bg.GradientStops.Add(new GradientStop(C("#0A4D60"), 1));
        dc.DrawRectangle(bg, null, new Rect(0, 0, w, h));
        // horizonte brillante
        dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(90, 90, 240, 210), Color.FromArgb(0, 90, 240, 210)), null, new Point(w * 0.5, h * 1.05), w * 0.7, h * 0.35);
    }

    private void DrawAurora(DrawingContext dc, double w, double h)
    {
        var cols = new[] { C("#3EE6C1"), C("#38BDF8"), C("#A78BFA") };
        for (int k = 0; k < 3; k++)
        {
            double baseY = h * (0.22 + k * 0.1), amp = h * 0.05, thick = h * (0.09 - k * 0.015);
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                double Y(double x) => baseY + Math.Sin(x * 0.006 + _t * (0.5 + k * 0.17) + k * 1.7) * amp + Math.Sin(x * 0.017 - _t * 0.9) * amp * 0.3;
                ctx.BeginFigure(new Point(0, Y(0)), true, true);
                for (double x = 0; x <= w; x += 16) ctx.LineTo(new Point(x, Y(x)), true, true);
                for (double x = w; x >= 0; x -= 16) ctx.LineTo(new Point(x, Y(x) + thick * (0.6 + 0.4 * Math.Sin(x * 0.01 + _t + k))), true, true);
            }
            g.Freeze();
            var c = cols[k];
            var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 0));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(115, c.R, c.G, c.B), 0.45));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1));
            dc.DrawGeometry(brush, null, g);
        }
    }

    private Point[]? _stars;
    private void DrawStars(DrawingContext dc, double w, double h)
    {
        if (_stars is null || _stars.Length == 0)
        {
            var r = new Random(77);
            _stars = Enumerable.Range(0, 70).Select(_ => new Point(r.NextDouble(), r.NextDouble() * 0.7)).ToArray();
        }
        for (int i = 0; i < _stars.Length; i++)
        {
            double tw = 0.5 + 0.5 * Math.Sin(_t * 2 + i * 1.7);
            double s = 1 + tw * 2.2;
            dc.PushOpacity(0.25 + tw * 0.75);
            dc.DrawEllipse(Star, null, new Point(_stars[i].X * w, _stars[i].Y * h), s, s);
            dc.Pop();
        }
    }
}
