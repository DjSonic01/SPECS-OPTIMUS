using System.Windows;

namespace Specs.Controls;

// Armado y capa móvil: nubes, olas, desprendimiento, témpanos, cóndor y nieve.
// Las formas que no cambian se arman en Resize; en Draw solo se mueven y se pintan.
internal sealed partial class GlaciarScene
{
    private sealed record Cloud(double X, double Y, double R, double A, Trazado[] Lenses);
    private sealed record Floe(double X, double Y, double R, double Ph, double V, Trazado Sub, Trazado Top,
        (Trazado Shape, string Color)[] Shades, Trazado[] Ridges, Trazado Ice, Trazado Water);
    private sealed record Flake(double X, double Y, double V, double R, double P);
    private sealed record Wave(double X, double D, double L, double P);
    private sealed record Glint(double X, double D, double P, double F);
    // Size: tamaño del hielo picado; E: tamaño de su copo en el borde de espuma
    private sealed record Debris(double A, double D, double P, double Size, double E);
    private sealed record Drop(double X, double V, double R, double D);

    private Cloud[] _clouds = null!;
    private Floe[] _floes = null!;
    private Flake[] _snow = null!;
    private Wave[] _waves = null!;
    private Glint[] _glints = null!;
    private Debris[] _debris = null!;
    private Drop[] _drops = null!;
    private Trazado _lake = null!, _splashClip = null!, _fallClip = null!;
    private Degradado _mist = null!, _flash = null!;

    // lentes de una nube: dx, dy, medio ancho, alto, bajo (todo en radios)
    private static readonly (double Dx, double Dy, double Rx, double Up, double Down, string Color)[] Lenses =
    {
        (0, 0, 1.15, .1, .12, "rgba(176,205,230,.75)"),   // además, 4 px más abajo
        (.05, 0, 1, .17, .06, "#eaf4fb"),
        (-.08, -.07, .66, .15, .04, "#ffffff"),
        (.3, .16, .72, .05, .025, "rgba(244,250,254,.9)"),
        (-.55, -.14, .5, .035, .015, "rgba(255,255,255,.85)"),
    };

    private static readonly double[][] FloeShapes =
    {
        new[] { -1, 0, -.86, -.2, -.62, -.24, -.45, -.5, -.2, -.58, .05, -.36, .34, -.3, .62, -.34, .88, -.14, 1, 0 },
        new[] { -1, 0, -.8, -.3, -.74, -.46, .1, -.5, .3, -.42, .68, -.44, .8, -.22, 1, 0 },
        new[] { -1, 0, -.7, -.1, -.38, -.16, -.12, -.42, .16, -.86, .3, -.6, .46, -.66, .7, -.22, 1, 0 },
        new[] { -1, 0, -.78, -.34, -.55, -.3, -.4, -.62, -.22, -.4, .12, -.18, .4, -.22, .62, -.46, .84, -.3, 1, 0 },
    };

    public void Resize(double w, double h)
    {
        W = w; H = h; S = h / 768;
        _wall = BuildWall(); _block = BuildBlock();
        _clouds = new[] { (.1, 105.0, 150.0, 1.0), (.43, 62, 210, .9), (.66, 128, 120, .8), (.9, 80, 170, 1) }
            .Select(a => MakeCloud(a.Item1, a.Item2, a.Item3 * S, a.Item4)).ToArray();
        // ordenados de lejos a cerca
        _floes = new[] { (.47, 592.0, 26.0, 1), (.665, 622, 64, 0), (.9, 600, 34, 3), (.545, 668, 44, 2), (.82, 694, 90, 1), (.73, 580, 15, 2), (.62, 724, 18, 3) }
            .Select((a, i) => MakeFloe(a.Item1, a.Item2, a.Item3 * S, FloeShapes[a.Item4], (i * 2.3) % 6, 1 + (i % 3) * .7))
            .OrderBy(f => f.Y).ToArray();
        var R = new Rng(1234);
        _snow = new Flake[110];
        for (int i = 0; i < _snow.Length; i++) _snow[i] = new(R.Next(), R.Next(), R.Next(9, 22), R.Next(.6, 1.7), R.Next(0, 6));
        _waves = new Wave[70];
        for (int i = 0; i < _waves.Length; i++) _waves[i] = new(R.Next(.27, 1.02), R.Next(), R.Next(10, 34), R.Next(0, 6));
        _glints = new Glint[46];
        for (int i = 0; i < _glints.Length; i++) _glints[i] = new(R.Next(.3, 1), R.Next(), R.Next(0, 6), R.Next(1, 2.4));
        _debris = new Debris[64];
        for (int i = 0; i < _debris.Length; i++) {
            double a = R.Next(0, TAU), d = Math.Pow(R.Next(), .6), size = R.Next(3, 11);
            _debris[i] = new(a, d, R.Next(0, 6), size * S, (1.2 + size * .7) * S * (.5 + d));
        }
        _drops = new Drop[40];
        for (int i = 0; i < _drops.Length; i++) _drops[i] = new(R.Next(-1, 1), R.Next(.35, 1), R.Next(.5, 1), R.Next(0, .3));
        BuildClips();

        _mist = new Degradado(0, 0, 0, 0, 0, 1);
        _mist.addColorStop(0, "#fafeff"); _mist.addColorStop(.55, "rgba(236,248,253,.6)"); _mist.addColorStop(1, "rgba(236,248,253,0)");
        double fx = W * .385 + 26 * S, fy = DeckY(W * .385) - 61 * S;
        _flash = new Degradado(fx, fy, 0, fx, fy, 18 * S);
        _flash.addColorStop(0, "rgba(255,255,255,.95)"); _flash.addColorStop(1, "rgba(255,255,255,0)");
    }

    private Cloud MakeCloud(double x, double y, double r, double a)
    {
        var lenses = new Trazado[Lenses.Length];
        for (int i = 0; i < lenses.Length; i++)
        {
            var l = Lenses[i];
            double cx = r * l.Dx, cy = r * l.Dy + (i == 0 ? 4 * S : 0), rx = r * l.Rx, up = r * l.Up, down = r * l.Down;
            var t = lenses[i] = new Trazado();
            t.moveTo(cx - rx, cy);
            t.bezierCurveTo(cx - rx * .45, cy - up, cx + rx * .4, cy - up * 1.1, cx + rx, cy);
            t.bezierCurveTo(cx + rx * .4, cy + down, cx - rx * .45, cy + down, cx - rx, cy);
        }
        return new Cloud(x, y * S, r, a, lenses);
    }

    /// <summary>Témpano en coordenadas propias: el origen está en la línea de flotación.</summary>
    private Floe MakeFloe(double x, double y, double r, double[] shape, double ph, double v)
    {
        var top = new Point[shape.Length / 2];
        for (int i = 0; i < top.Length; i++) top[i] = P(shape[i * 2] * r, shape[i * 2 + 1] * r);
        // caras en sombra debajo de cada cresta
        var shades = new List<(Trazado, string)>();
        var ridges = new List<Trazado>();
        for (int j = 1; j < top.Length - 2; j++)
        {
            Point a = top[j], d = top[j + 1];
            if (d.Y > a.Y) shades.Add((Shape([a, d, P(d.X * .9 + r * .05, -r * .03), P(a.X + r * .09, -r * .02)]), j % 2 != 0 ? "#9fd4ee" : "#7fc3e7"));
            else ridges.Add(Shape([a, P(a.X + r * .1, -r * .04)], false));
        }
        return new Floe(x, y * S, r, ph, v,
            Shape([P(-r * 1.08, 0), P(-r * .95, r * .26), P(-r * .4, r * .48), P(r * .15, r * .4), P(r * .6, r * .52), P(r, r * .22), P(r * 1.05, 0)]),
            Shape(top), shades.ToArray(), ridges.ToArray(),
            Shape([P(-r, 0), P(-r * .5, -r * .11), P(r * .1, -r * .05), P(r * .7, -r * .13), P(r, 0), P(r * .5, r * .07), P(-r * .5, r * .07)]),
            Shape([P(-r * 1.06, r * .04), P(r * 1.04, r * .04)], false));
    }

    private void BuildClips()
    {
        // lago visible: debajo de la pared y por encima de la ladera
        var lake = new List<Point> { P(0, 522 * S), P(W * .3, 522 * S) };
        for (double f = .32; f <= 1.001; f += .085) lake.Add(P(W * f, BaseY(W * f) + 3 * S));
        lake.Add(P(W, H)); lake.Add(P(W * .45, H));
        for (double f = .42; f >= 0; f -= .03) lake.Add(P(W * f, Math.Min(HillY(W * f), DeckY(W * f) - 36 * S) - 34 * S));
        _lake = Shape(lake.ToArray());
        double iy = _block.B + 16 * S;
        _fallClip = new Trazado(); _fallClip.rect(0, 0, W, iy);
        _splashClip = new Trazado(); _splashClip.rect(0, 0, W, iy + 12 * S);
    }

    // ---------- cuadro ----------
    public void Draw(Lienzo c, double w, double h, double t)
    {
        double p = t >= 30 ? (t - 30) % 30 : -1;   // segundos desde el último desprendimiento
        DrawClouds(c, t);
        c.lineCap = "round";
        DrawWaves(c, t);
        DrawCalving(c, p);
        DrawFoamLine(c, t);
        DrawGlints(c, t);
        foreach (var f in _floes) DrawFloe(c, f, t, p);
        DrawCondor(c, t);
        DrawFlash(c, t);
        DrawSnow(c, t);
    }

    private void DrawClouds(Lienzo c, double t)
    {
        double span = W + 500 * S;
        foreach (var k in _clouds)
        {
            double x = (k.X * W + t * 3.2 * S + 250 * S) % span - 250 * S;
            c.save();
            c.translate(x, k.Y);
            c.globalAlpha = k.A * .92;
            for (int i = 0; i < Lenses.Length; i++) { c.fillStyle = Lenses[i].Color; c.fill(k.Lenses[i]); }
            c.restore();
        }
    }

    /// <summary>Olas horizontales, en dos pasadas (claras y oscuras).</summary>
    private void DrawWaves(Lienzo c, double t)
    {
        for (int pass = 0; pass < 2; pass++)
        {
            c.beginPath();
            for (int i = pass; i < _waves.Length; i += 2)
            {
                var v = _waves[i];
                double x = v.X * W + Math.Sin(t * .5 + v.P) * 12 * S, y = BaseY(x) + (8 + v.D * v.D * 185) * S;
                if (x < W * .45 && y > HillY(x) - 30 * S) continue;
                double l = v.L * S * (.55 + v.D) * (.8 + .2 * Math.Sin(t * 1.3 + v.P));
                c.moveTo(x - l, y); c.quadraticCurveTo(x, y - 2.5 * S, x + l, y);
            }
            c.strokeStyle = pass != 0 ? "rgba(25,103,132,.3)" : "rgba(222,247,250,.55)"; c.lineWidth = 1.6 * S; c.stroke();
        }
    }

    /// <summary>Espuma junto a la pared.</summary>
    private void DrawFoamLine(Lienzo c, double t)
    {
        c.beginPath();
        int i = 0;
        for (double x = W * .31; x < W; x += 26 * S, i++)
        {
            double y = BaseY(x) + (3 + Math.Sin(t * 1.4 + i * 1.7) * 1.2) * S, l = (8 + 6 * Math.Sin(t * .8 + i * 2.3)) * S;
            c.moveTo(x, y); c.lineTo(x + l + 5 * S, y);
        }
        c.strokeStyle = "rgba(248,254,255,.85)"; c.lineWidth = 2.2 * S; c.stroke();
    }

    private void DrawGlints(Lienzo c, double t)
    {
        foreach (var g in _glints)
        {
            double s = Math.Max(0, Math.Sin(t * g.F + g.P)), s3 = s * s * s, a = s3 * s3;
            if (a < .05) continue;
            double x = g.X * W, y = BaseY(x) + (10 + g.D * 170) * S;
            if (x < W * .45 && y > HillY(x) - 30 * S) continue;
            c.globalAlpha = a;
            Oval(c, x, y, 7 * S * a, 1.2 * S, "#ffffff"); Oval(c, x, y, 1.2 * S, 3.5 * S * a, "#ffffff");
        }
        c.globalAlpha = 1;
    }

    private void DrawFloe(Lienzo c, Floe f, double t, double p)
    {
        double x = f.X * W + Math.Sin(t * .021 * f.V + f.Ph) * 42 * S, y = f.Y + Math.Sin(t * .9 + f.Ph) * 1.6 * S, rot = Math.Sin(t * .6 + f.Ph) * .022;
        // la onda del desprendimiento lo sacude al pasar
        if (p >= 3)
        {
            double dx = x - _block.Cx, dy = (f.Y - _block.B) * 3.2, q = p - 3 - Math.Sqrt(dx * dx + dy * dy) / (170 * S);
            if (q > 0 && q < 5)
            {
                double k = Math.Exp(-q * .7);
                y += Math.Sin(q * 5.5) * 8 * S * k; rot += Math.Sin(q * 4.3) * .14 * k;
            }
        }
        double r = f.R;
        Oval(c, x, y + r * .06, r * 1.3, r * .22, "rgba(225,248,250,.45)");
        c.save(); c.translate(x, y); c.rotate(rot);
        c.globalAlpha = .55; c.fillStyle = "#a5e8ee"; c.fill(f.Sub); c.globalAlpha = 1;
        c.fillStyle = "#eefaff"; c.fill(f.Top);
        foreach (var (shape, color) in f.Shades) { c.fillStyle = color; c.fill(shape); }
        c.strokeStyle = "#b9e2f4"; c.lineWidth = 1.2 * S;
        foreach (var ridge in f.Ridges) c.stroke(ridge);
        c.fillStyle = "#a8dbf1"; c.fill(f.Ice);
        c.strokeStyle = "rgba(255,255,255,.9)"; c.lineWidth = 1.5 * S; c.stroke(f.Water);
        c.restore();
    }

    private static readonly string CondorDark = "#1b2230";

    private void DrawCondor(Lienzo c, double t)
    {
        double a = t * .13 + .6, x = W * .68 + Math.Cos(a) * W * .25, y = (300 + Math.Sin(a) * 110 + Math.Sin(a * 2.3) * 18) * S;
        double dir = -Math.Sin(a) >= 0 ? 1 : -1, k = S * (.95 + .2 * Math.Sin(a)), flex = Math.Sin(t * .7) * 4;
        c.save(); c.translate(x, y); c.rotate(Math.Cos(a) * .16); c.scale(k * Math.Clamp(Math.Abs(Math.Sin(a)) * 2.5, .65, 1), k);
        for (int sd = -1; sd <= 1; sd += 2)
        {
            Poly(c, [P(sd * 4, -4), P(sd * 24, -9 - flex), P(sd * 46, -10 - flex * 1.8), P(sd * 50, -4 - flex * 1.8), P(sd * 26, 4 - flex * .5), P(sd * 5, 6)], CondorDark);
            for (int i = 0; i < 5; i++) Line(c, [P(sd * 43, -9 - flex * 1.8 + i * 1.8), P(sd * (61 - i * 2.5), -17 + i * 5 - flex * 2.2)], CondorDark, 2.1);
            Poly(c, [P(sd * 12, -3), P(sd * 38, -7 - flex * 1.3), P(sd * 36, -2 - flex)], "#dfe8ef");
        }
        Oval(c, 0, 0, 7, 6, CondorDark);
        Poly(c, [P(-5, 3), P(5, 3), P(8, 15), P(0, 13), P(-8, 15)], CondorDark);
        Oval(c, dir * 6, -3, 4.5, 3.6, "#ffffff");
        Oval(c, dir * 9.5, -5, 3, 2.6, "#8a5a56");
        c.restore();
    }

    /// <summary>Destello de la cámara del visitante.</summary>
    private void DrawFlash(Lienzo c, double t)
    {
        double fl = t % 7 - 5;
        if (fl <= 0 || fl >= .2) return;
        double x = W * .385 + 26 * S, y = DeckY(W * .385) - 61 * S;
        c.fillStyle = _flash; c.fillRect(x - 18 * S, y - 18 * S, 36 * S, 36 * S);
    }

    private void DrawSnow(Lienzo c, double t)
    {
        c.fillStyle = "rgba(255,255,255,.85)";
        foreach (var f in _snow)
        {
            double y = (f.Y * H + t * f.V * S) % H, x = (f.X * W + t * 7 * S + Math.Sin(t * .8 + f.P) * 9 * S) % W;
            // una elipse por copo cuesta menos que un solo trazado de pantalla completa
            c.beginPath(); c.arc(x, y, f.R * S, 0, TAU); c.fill();
        }
    }

    // ---------- desprendimiento ----------
    private void DrawCalving(Lienzo c, double p)
    {
        var k = _block;
        double ix = k.Cx - 20 * S, iy = k.B + 16 * S;
        DrawCrackDust(c, p);
        DrawFallingBlock(c, p, iy);
        DrawChunks(c, p, iy);
        double q = p - 3;
        if (q < 0 || p >= 24) return;
        DrawRings(c, q, ix, iy);
        DrawIceRubble(c, p, q, ix, iy);
        DrawSplash(c, q, ix, iy);
    }

    /// <summary>Polvo de hielo en la grieta.</summary>
    private void DrawCrackDust(Lienzo c, double p)
    {
        if (p < 0 || p >= 1.9) return;
        var k = _block;
        for (int i = 0; i < 11; i++)
        {
            double v = p - i * .09;
            if (v > 0 && v < 1.5)
                DrawPuff(c, k.X0 + (.27 + (i % 2) * .43 + (i * 7 % 5) * .02) * (k.X1 - k.X0), k.B - k.H * (.92 - (i % 5) * .17) + v * v * 26 * S, (5 + v * 15) * S, (1 - v / 1.5) * .95);
        }
    }

    private void DrawPuff(Lienzo c, double x, double y, double r, double a)
    {
        if (a <= 0) return;
        c.globalAlpha = a * .45; Oval(c, x + r * .12, y + r * .2, r * 1.08, r * .85, "#8fbfe0");
        c.globalAlpha = a * .6; Oval(c, x, y, r, r * .8, "#ffffff");
        c.globalAlpha = a * .7; Oval(c, x - r * .3, y + r * .1, r * .6, r * .5, "#ffffff"); Oval(c, x + r * .35, y - r * .15, r * .5, r * .45, "#eaf7fd");
        c.globalAlpha = 1;
    }

    /// <summary>El bloque se raja, se inclina hacia adelante y cae (1,4 a 3 s); a los 24 s vuelve a aparecer.</summary>
    private void DrawFallingBlock(Lienzo c, double p, double iy)
    {
        var k = _block;
        if (p < 0 || p >= 24)
        {
            c.globalAlpha = p < 0 ? 1 : Sm((p - 24) / 4.5); PaintBlock(c, 0); c.globalAlpha = 1;
            return;
        }
        if (p >= 3.3) return;
        double lean = Sm((p - .7) / .9), e = Math.Clamp((p - 1.4) / 1.6, 0, 1), sink = Math.Clamp((p - 2.9) / .4, 0, 1);
        e *= e;
        c.save(); c.clip(_fallClip);
        // gira sobre el pie: se ensancha y se acorta al venirse hacia adelante
        c.translate(k.Cx - lean * 6 * S - e * 26 * S, k.B + lean * 4 * S + e * k.H * .52 + sink * k.H * .5);
        c.rotate(-lean * .075 - e * .4);
        c.scale(1 + lean * .04 + e * .16, 1 - lean * .05 - e * .34);
        c.translate(-k.Cx, -k.B);
        PaintBlock(c, p / 1.2);
        c.globalAlpha = Sm((p - .8) / .6); c.strokeStyle = "rgba(8,60,112,.6)"; c.lineWidth = 2.4 * S; c.stroke(k.Rim); c.globalAlpha = 1;
        c.restore();
        // hielo pulverizado al pie y en el canto
        if (p <= 1.4) return;
        for (int i = 0; i < 9; i++)
        {
            double v = Math.Clamp((p - 1.4 - (i % 4) * .14) / 1.3, 0, 1);
            if (v > 0) DrawMist(c, k.X0 + (k.X1 - k.X0) * (i / 8.0) - e * 30 * S, Lerp(k.B - k.H * (.12 + (i % 3) * .34), iy - 8 * S, e), (14 + 30 * v) * S, (12 + 24 * v) * S, .8 * Math.Sin(Math.Min(1, v) * 2.4));
        }
    }

    /// <summary>Trozos que se sueltan.</summary>
    private void DrawChunks(Lienzo c, double p, double iy)
    {
        if (p < 0 || p >= 4) return;
        foreach (var d in _block.Chunks)
        {
            double v = p - d.T0;
            if (v <= 0) continue;
            double x = d.X + d.Vx * v, y = d.Y + 130 * S * v * v;
            if (y > iy) continue;
            c.save(); c.translate(x, y); c.rotate(d.Spin * v);
            c.fillStyle = "#e9f8ff"; c.fill(d.Ice);
            c.fillStyle = "#4aa0d2"; c.fill(d.Shade);
            c.restore();
            DrawMist(c, x, y - d.R * 2, d.R * 1.8, d.R * 2.6, .45);
        }
    }

    /// <summary>Bruma suave: un halo de radio 1 escalado.</summary>
    private void DrawMist(Lienzo c, double x, double y, double rx, double ry, double a)
    {
        if (a <= 0) return;
        c.save(); c.translate(x, y); c.scale(rx, ry);
        c.globalAlpha = a;
        c.fillStyle = _mist; c.beginPath(); c.arc(0, 0, 1, 0, TAU); c.fill();
        c.restore();
    }

    /// <summary>Onda elíptica que cruza el lago.</summary>
    private void DrawRings(Lienzo c, double q, double ix, double iy)
    {
        if (q >= 5.5 + 3 * .55) return;
        c.save(); c.clip(_lake);
        for (int i = 0; i < 4; i++)
        {
            double v = q - i * .55;
            if (v <= 0 || v > 5.5) continue;
            double rx = (30 + v * 170) * S, a = 1 - v / 5.5;
            c.beginPath(); c.ellipse(ix, iy, rx, rx * .24, 0, 0, TAU); c.strokeStyle = Lienzo.Rgba(244, 253, 255, a * .9); c.lineWidth = (2 + 5 * a) * S; c.stroke();
            c.beginPath(); c.ellipse(ix, iy + 6 * S, rx, rx * .24, 0, 0, TAU); c.strokeStyle = Lienzo.Rgba(24, 100, 128, a * .45); c.lineWidth = 4 * S * a + S; c.stroke();
        }
        c.restore();
    }

    /// <summary>Espuma y hielo picado que se aclaran.</summary>
    private void DrawIceRubble(Lienzo c, double p, double q, double ix, double iy)
    {
        double fade = 1 - Sm((q - 9) / 10), spread = .25 + .75 * Sm(q / 5);
        if (fade <= 0) return;
        c.globalAlpha = fade * .55; Oval(c, ix, iy + 4 * S, 92 * S * spread, 15 * S * spread, "#eefcff");
        c.globalAlpha = fade;
        // todos los trozos de un color van en un solo trazado: mucho más barato de pintar
        for (int pass = 0; pass < 2; pass++)
        {
            c.beginPath();
            foreach (var d in _debris)
            {
                double x = ix + Math.Cos(d.A) * d.D * 130 * S * spread, y = iy + 5 * S + Math.Sin(d.A) * d.D * 30 * S * spread + Math.Sin(p * 2 + d.P) * S, r = d.Size;
                c.moveTo(x - r, y);
                if (pass == 0) { c.lineTo(x - r * .3, y - r * .8); c.lineTo(x + r * .7, y - r * .5); c.lineTo(x + r, y); }
                else { c.lineTo(x + r, y); c.lineTo(x + r * .3, y + r * .5); }
                c.closePath();
            }
            c.fillStyle = pass == 0 ? "#f7fdff" : "#3f9cc9"; c.fill();
        }
        c.globalAlpha = 1;
    }

    /// <summary>Salpicadura: masa redondeada en abanico, chorros curvos, gotas y borde de espuma.</summary>
    private void DrawSplash(Lienzo c, double q, double ix, double iy)
    {
        if (q < 2.7)
        {
            double gone = Sm((q - 1.5) / 1.2);
            c.save(); c.clip(_splashClip);
            DrawSplashBody(c, q, ix, iy, gone);
            DrawJets(c, q, ix, iy, gone);
            c.restore();
        }
        DrawFoamRim(c, q, ix, iy);
        // bruma que se abre y queda flotando
        double open = Sm(q / 3), m = Sm(q / .5) * (1 - Sm((q - 3.5) / 3.5));
        for (int i = -2; i <= 2; i++)
            DrawMist(c, ix + i * (30 + 46 * open) * S + q * 6 * S, iy - (30 - Math.Abs(i) * 8 + 14 * Sm(q / 2)) * S, (46 + 46 * open) * S, (26 + 24 * open) * S, m * (.62 - Math.Abs(i) * .08));
    }

    /// <summary>Cuerpo de agua: muchas bolas que suben y caen en abanico.</summary>
    private void DrawSplashBody(Lienzo c, double q, double ix, double iy, double gone)
    {
        for (int i = 0; i < _drops.Length; i++)
        {
            var d = _drops[i];
            double v = q - d.D * .6;
            if (v <= 0) continue;
            double up = Math.Sin(Math.Clamp(v / (1.1 + d.V * .9), 0, 1) * Math.PI), centre = 1 - Math.Abs(d.X) * .6;
            double x = ix + d.X * (30 + 62 * Sm(v / 1.4)) * S, y = iy - up * d.V * 132 * centre * S, rr = (7 + 11 * d.R + 5 * v) * S * (.45 + .55 * up);
            c.globalAlpha = (1 - gone) * .5;
            Oval(c, x + 3 * S, y + 4 * S, rr, rr * .9, "#7fc4dc");
            c.globalAlpha = (1 - gone) * .66;
            Oval(c, x, y, rr * .86, rr * .8, i % 3 != 0 ? "#f3fcff" : "#cdeef7");
            Oval(c, Lerp(x, ix, .25), Lerp(y, iy, .4), rr * .8, rr * .9, "#e4f7fc");
        }
    }

    /// <summary>Chorros curvos con su gota de punta y gotitas sueltas.</summary>
    private void DrawJets(Lienzo c, double q, double ix, double iy, double gone)
    {
        double g = 340 * S;
        for (int i = 0; i < 15; i++)
        {
            double side = i / 14.0 * 2 - 1;
            var d = _drops[i + 6];
            double v = q - d.D * .5;
            if (v <= 0 || v > 2.1) continue;
            double vx = (side * 112 + d.X * 22) * S, vy = (325 - Math.Abs(side) * 125) * (.7 + .4 * d.V) * S;
            Point At(double k) => P(ix + side * 22 * S + vx * k, iy - vy * k + g * k * k / 2);
            double from = Math.Max(0, v - .55);
            var a = At(from);
            for (int j = 1; j <= 6; j++)
            {
                var b = At(Lerp(from, v, j / 6.0));
                c.globalAlpha = (1 - gone) * (.08 + .6 * j / 6);
                Line(c, [a, b], "#f6fdff", (1 + j * .6) * S * (.6 + d.R * .6));
                a = b;
            }
            c.globalAlpha = 1 - Sm((v - 1.5) / .6);
            Oval(c, a.X, a.Y, (1.8 + 2 * d.R) * S, (2.2 + 2.4 * d.R) * S, "#ffffff");
            c.beginPath();
            for (int j = 1; j < 7; j++)
            {
                var n = _drops[(i * 3 + j * 5) % _drops.Length];
                var b = At(Math.Max(0, v - .07 * j + .12));
                double x = b.X + n.X * 17 * S, y = b.Y + (n.V - .65) * 40 * S, rx = Math.Max(.1, (.8 + 1.8 * n.R - .8) * S);
                c.moveTo(x + rx, y);
                c.ellipse(x, y, rx, Math.Max(.1, (.6 + 2 * n.R - .5) * S), 0, 0, TAU);
            }
            c.fill();
        }
    }

    /// <summary>Borde de espuma irregular.</summary>
    private void DrawFoamRim(Lienzo c, double q, double ix, double iy)
    {
        double grow = .35 + .65 * Sm(q / 1.3), fade = 1 - Sm((q - 2.2) / 2);
        if (fade <= 0) return;
        c.globalAlpha = fade * .85;
        for (int pass = 0; pass < 2; pass++)
        {
            c.beginPath();
            for (int i = 0; i < _debris.Length; i++)
            {
                if ((i % 4 == 0) != (pass == 1)) continue;
                var d = _debris[i];
                double a = i / (double)_debris.Length * TAU, m = .82 + d.D * .4, r = d.E;
                double x = ix + Math.Cos(a) * 112 * S * grow * m + Math.Sin(i * 7.3) * 9 * S, y = iy + Math.Sin(a) * 21 * S * grow * m + Math.Sin(i * 4.1) * 4 * S;
                c.moveTo(x - r * 2, y);
                c.lineTo(x - r, y - r * .7); c.lineTo(x - r * .2, y - r * .3); c.lineTo(x + r * .6, y - r * 1.1); c.lineTo(x + r * 1.2, y - r * .2);
                c.lineTo(x + r * 2.1, y); c.lineTo(x + r * .5, y + r * .6); c.lineTo(x - r, y + r * .4);
                c.closePath();
            }
            c.fillStyle = pass == 0 ? "#f8feff" : "#d4f1f8"; c.fill();
        }
        c.globalAlpha = 1;
    }
}
