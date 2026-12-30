using System.Windows.Media;
using static Specs.Controls.Boceto;

namespace Specs.Controls;

/// <summary>Complejo Subterráneo: pozo de investigación tallado en la roca, con un anillo de energía suspendido.
/// Las luces pasan a emergencia si sube la temperatura.</summary>
internal sealed class ComplejoScene : ILoadScene
{
    private const double RX = 236, RY = 62;   // anillo

    private double W, H, S, CX, CY;
    private SceneLoad _load = SceneLoad.Empty;
    private (double X, double Y, double R, double V, double F)[] _dust = [];
    private readonly double[] _arcs = new double[40];

    // degradados que no cambian de un cuadro a otro
    private Degradado? _lampWhite, _lampRed, _winGreen, _winRed;
    private (Degradado Soft, Degradado Core)? _beamGreen, _beamRed;

    private static readonly Color Green = Color.FromRgb(150, 255, 214), Red = Color.FromRgb(255, 96, 64);

    public void SetLoad(in SceneLoad load) => _load = load;

    public void Resize(double w, double h)
    {
        W = w; H = h; S = h / 768; CX = w * .68; CY = h * .52;
        var R = new Rng(41);
        _dust = new (double, double, double, double, double)[60];
        for (int i = 0; i < _dust.Length; i++) _dust[i] = (R.Next(), R.Next(), R.Next(.5, 1.8), R.Next(4, 14), R.Next(0, TAU));
        for (int i = 0; i < _arcs.Length; i++) _arcs[i] = R.Next(-1, 1);
        _lampWhite = _lampRed = _winGreen = _winRed = null;
    }

    // ---------- capa fija ----------

    private void Pipe(Lienzo c, ReadOnlySpan<double> p, double r, string a, string b, string l)
    {
        Line(c, p, b, r * 2 * S);
        Line(c, p, a, r * 1.45 * S);
        Span<double> q = stackalloc double[p.Length];
        for (int i = 0; i < p.Length; i++) q[i] = i % 2 == 1 ? p[i] - r * .5 * S : p[i];
        Line(c, q, l, r * .32 * S);
    }

    private void Stripes(Lienzo c, double x, double y, double w, double h)
    {
        c.save(); c.beginPath(); c.rect(x, y, w, h); c.clip();
        Rect(c, x, y, w, h, "#d9a62e");
        for (int i = -2; i < w / (20 * S) + 2; i++)
            Poly(c, [x + i * 20 * S, y + h, x + i * 20 * S + 10 * S, y + h, x + i * 20 * S + 10 * S + h, y, x + i * 20 * S + h, y], "#1d1f1e");
        c.restore();
    }

    public void Still(Lienzo c, double w, double h)
    {
        c.fillStyle = Vg(c, 0, H, "#0d1213", "#1b2526", "#263231", "#141a1a"); c.fillRect(0, 0, W, H);
        // roca del fondo y pozo vertical
        var R = new Rng(12);
        Span<double> p = stackalloc double[14];
        for (int i = 0; i < 46; i++)
        {
            double x = R.Next(0, W), y = R.Next(0, H * .9), r = R.Next(30, 120) * S;
            for (int k = 0; k < 7; k++)
            {
                double a = k / 7.0 * TAU;
                p[k * 2] = x + Math.Cos(a) * r * R.Next(.7, 1.2);
                p[k * 2 + 1] = y + Math.Sin(a) * r * R.Next(.5, .9);
            }
            bool dark = R.Next() < .5;
            double alpha = R.Next(.05, .12);
            Poly(c, p, dark ? Lienzo.Rgba(0, 0, 0, alpha) : Lienzo.Rgba(120, 140, 130, alpha));
        }
        c.fillStyle = Hg(c, CX - 330 * S, CX + 330 * S, "#0b0f10", "#2b3736", "#3a4845", "#2b3736", "#0b0f10");
        c.fillRect(CX - 330 * S, 0, 660 * S, H);
        for (int y = -10; y < 780; y += 74)
        {
            Rect(c, CX - 330 * S, y * S, 660 * S, 5 * S, "rgba(0,0,0,.35)");
            Rect(c, CX - 330 * S, (y + 5) * S, 660 * S, 2 * S, "rgba(200,220,210,.07)");
            for (int i = 0; i < 9; i++) Oval(c, CX + (-300 + i * 75) * S, (y + 20) * S, 3 * S, 3 * S, "rgba(0,0,0,.45)");
        }
        for (int s = -1; s <= 1; s += 2)
        {
            double x = CX + s * 330 * S;
            c.fillStyle = Hg(c, x - 34 * S, x + 34 * S, "#4c5a55", "#6b7a72", "#39443f"); c.fillRect(x - 34 * S, 0, 68 * S, H);
            for (int y = 40; y < 768; y += 128)
            {
                Rect(c, x - 42 * S, y * S, 84 * S, 26 * S, "#55635c");
                Rect(c, x - 42 * S, y * S, 84 * S, 4 * S, "#8a988e");
                Rect(c, x - 42 * S, (y + 22) * S, 84 * S, 5 * S, "rgba(0,0,0,.35)");
            }
        }
        // pared de hormigón izquierda con puertas y ventanal de control
        double lx = CX - 372 * S;
        c.fillStyle = Vg(c, 0, H, "#1b2322", "#36423e", "#2a3431"); c.fillRect(0, 0, lx, H);
        for (double x = lx; x > -200 * S; x -= 176 * S)
        {
            Rect(c, x - 3 * S, 0, 3 * S, H, "rgba(0,0,0,.34)");
            Rect(c, x, 0, 2 * S, H, "rgba(220,235,225,.06)");
            foreach (int y in (ReadOnlySpan<int>)[210, 420, 600])
            {
                Oval(c, x - 24 * S, y * S, 4 * S, 4 * S, "rgba(0,0,0,.4)");
                Oval(c, x - 152 * S, y * S, 4 * S, 4 * S, "rgba(0,0,0,.4)");
            }
        }
        foreach (int y in (ReadOnlySpan<int>)[180, 392]) Rect(c, 0, y * S, lx, 3 * S, "rgba(0,0,0,.3)");
        Rect(c, 262 * S, 420 * S, 240 * S, 92 * S, "#121716");
        Rect(c, 254 * S, 412 * S, 256 * S, 9 * S, "#6d7a72");
        Rect(c, 254 * S, 511 * S, 256 * S, 11 * S, "#46524c");
        Pipe(c, [0, 556 * S, lx + 10 * S, 556 * S, lx + 10 * S, 768 * S], 13, "#7b5b3a", "#3b2b1c", "#c49a68");
        Pipe(c, [0, 586 * S, lx - 26 * S, 586 * S, lx - 26 * S, 768 * S], 9, "#4b6a6c", "#223234", "#8fb4b2");
        for (int x = 60; x < lx / S; x += 150) Rect(c, x * S, 540 * S, 12 * S, 62 * S, "#2b3431");
        Pipe(c, [CX + 384 * S, 0, CX + 384 * S, 300 * S, W + 20, 300 * S], 15, "#5b6862", "#28312e", "#9aa89f");
        Pipe(c, [CX + 420 * S, 0, CX + 420 * S, 262 * S, W + 20, 262 * S], 9, "#7b5b3a", "#3b2b1c", "#c49a68");
        // pasarelas
        Walk(c, 0, 640 * S, CX - 270 * S);
        Walk(c, CX + 270 * S, 584 * S, W + 10);
        // emisores de arriba y de abajo
        Emit(c, CX, 0, 1);
        Emit(c, CX, H, -1);
    }

    private void Emit(Lienzo c, double x, double y, int d)
    {
        c.save(); c.translate(x, y); c.scale(S, S * d);
        c.fillStyle = Hg(c, -110, 110, "#2a3330", "#8a978e", "#aab6ac", "#59665f", "#222a28");
        Path(c, [-120, 0, -120, 70, -76, 108, -76, 140, -34, 182, 34, 182, 76, 140, 76, 108, 120, 70, 120, 0]);
        c.fill();
        foreach (int yy in (ReadOnlySpan<int>)[70, 108, 140])
            Rect(c, -120 + (yy - 70) * .8, yy, 240 - (yy - 70) * 1.6, 5, "rgba(0,0,0,.35)");
        Rect(c, -30, 178, 60, 7, "#d6f4e6");
        c.restore();
    }

    private void Walk(Lienzo c, double x0, double y, double x1)
    {
        Rect(c, x0, y, x1 - x0, 12 * S, "#4b5751");
        Rect(c, x0, y, x1 - x0, 3 * S, "#93a097");
        Stripes(c, x0, y + 12 * S, x1 - x0, 9 * S);
        for (double x = x0; x < x1; x += 46 * S)
        {
            Rect(c, x, y - 48 * S, 3 * S, 48 * S, "#6a766f");
            Line(c, [x, y + 21 * S, x + 23 * S, y + 58 * S, x + 46 * S, y + 21 * S], "#2e3733", 4 * S);
        }
        Rect(c, x0, y - 50 * S, x1 - x0, 4 * S, "#8a978e");
        Rect(c, x0, y - 26 * S, x1 - x0, 2 * S, "#6a766f");
    }

    // ---------- capa móvil ----------

    private void Ring(Lienzo c, double t, bool front, Color hot)
    {
        c.save(); c.translate(CX, CY); c.rotate(Math.Sin(t * .4) * .05); c.scale(S, S);
        double a0 = front ? 0 : Math.PI, a1 = a0 + Math.PI;
        c.lineCap = "butt";
        RingBand(c, 1, 34, "#1f2826", a0, a1);
        RingBand(c, 1, 26, "#6f7d75", a0, a1);
        RingBand(c, .985, 9, "#a9b5ab", a0, a1);
        const int n = 18;
        for (int i = 0; i < n; i++)
        {
            double a = (i / (double)n * TAU + t * .5) % TAU;
            if ((a < Math.PI) != front) continue;
            double x = Math.Cos(a) * RX, y = Math.Sin(a) * RY, w = 5 + Math.Abs(Math.Sin(a)) * 13;
            c.fillStyle = Lienzo.Rgba(hot.R, hot.G, hot.B, .45 + .55 * Math.Abs(Math.Sin(t * 3 + i)));
            c.fillRect(x - w / 2, y - 6, w, 12);
        }
        c.restore();
    }

    private static void RingBand(Lienzo c, double r, double width, string color, double a0, double a1)
    {
        c.beginPath(); c.ellipse(0, 0, RX * r, RY * r, 0, a0, a1);
        c.strokeStyle = color; c.lineWidth = width; c.stroke();
    }

    private void Bolt(Lienzo c, double x0, double y0, double x1, double y1, double t, int j, Color col, double lw)
    {
        const int n = 9;
        int q = (int)Math.Floor(t * 14);
        Span<double> p = stackalloc double[(n + 1) * 2];
        for (int i = 0; i <= n; i++)
        {
            double k = i / (double)n, d = Math.Sin(k * Math.PI) * 34 * S;
            p[i * 2] = Lerp(x0, x1, k) + _arcs[(q * 7 + i * 3 + j * 11) % 40] * d;
            p[i * 2 + 1] = Lerp(y0, y1, k) + _arcs[(q * 5 + i * 5 + j * 7) % 40] * d * .5;
        }
        Line(c, p, col, lw * S);
    }

    private void Tech(Lienzo c, double x, double y, double k, double t, int i)
    {
        c.save(); c.translate(x, y); c.scale(k * S, k * S);
        double s = Math.Sin(t * .8 + i);
        c.fillStyle = "#e4e3d6"; c.beginPath(); c.moveTo(-9, 0); c.lineTo(-11, -30); c.quadraticCurveTo(0, -40 + s, 11, -30); c.lineTo(9, 0); c.closePath(); c.fill();
        Rect(c, -1, -32, 2, 32, "#b9baa9");
        c.fillStyle = "#5a4334"; c.beginPath(); c.ellipse(0, -42 + s, 6, 7, 0, 0, TAU); c.fill();
        c.fillStyle = "#e8b52f"; c.beginPath(); c.ellipse(0, -46 + s, 7.4, 5, 0, Math.PI, TAU); c.fill();
        c.restore();
    }

    private static Degradado Beam(Lienzo c, params Color[] stops)
    {
        var g = c.createLinearGradient(-1, 0, 1, 0);
        for (int i = 0; i < stops.Length; i++) g.addColorStop(i / (stops.Length - 1.0), stops[i]);
        return g;
    }

    private static (Degradado, Degradado) Beams(Lienzo c, Color hot)
    {
        Color none = Color.FromArgb(0, hot.R, hot.G, hot.B), mid = Color.FromArgb(230, hot.R, hot.G, hot.B);
        return (Beam(c, none, Color.FromArgb(107, hot.R, hot.G, hot.B), none), Beam(c, none, mid, Colors.White, mid, none));
    }

    public void Draw(Lienzo c, double w, double h, double t)
    {
        double cpu = _load.Cpu;
        double em = Sm((_load.Temp - .62) / .2), e = t % 32 - 24;
        double ev = e > 0 && e < 6 ? Sm(e / 1.2) * Sm((6 - e) / 1.6) : 0;
        double dim = e > -1.4 && e < 0 ? ((int)Math.Floor(t * 9) % 2 != 0 ? .35 : 1) : 1;
        bool alert = em > .5;
        Color hot = alert ? Red : Green;
        double en = Clamp(.35 + cpu * .5 + ev * .6, 0, 1), pul = .85 + .15 * Math.Sin(t * 5);
        // lámparas
        double alarm = .5 + .5 * Math.Sin(t * 4);
        for (int i = 0; i < 3; i++)
        {
            double x = (300 + i * 190) * S, y = 196 * S;
            if (x > CX - 380 * S) continue;
            Rect(c, x - 34 * S, y - 8 * S, 68 * S, 9 * S, "#0f1413");
            Rect(c, x - 30 * S, y, 60 * S, 5 * S, alert ? Lienzo.Rgba(255, 70, 50, .4 + .6 * alarm) : Lienzo.Rgba(240, 250, 220, .92 * dim));
            var cone = alert
                ? _lampRed ??= Vg(c, y, y + 250 * S, "rgba(255,70,50,1)", "rgba(228,240,205,0)")
                : _lampWhite ??= Vg(c, y, y + 250 * S, "rgba(228,240,205,1)", "rgba(228,240,205,0)");
            c.save();
            c.globalAlpha = alert ? .32 * alarm : .2 * dim;
            c.fillStyle = cone;
            Path(c, [x - 30 * S, y + 5 * S, x + 30 * S, y + 5 * S, x + 104 * S, y + 250 * S, x - 104 * S, y + 250 * S]);
            c.fill();
            c.restore();
        }
        if (em > 0) Rect(c, 0, 0, W, H, Lienzo.Rgba(255, 40, 24, .13 * em * alarm));
        // ventanal de control
        Rect(c, 266 * S, 424 * S, 232 * S, 84 * S, alert ? "#3a1712" : "#1f3a36");
        c.fillStyle = alert
            ? _winRed ??= Vg(c, 424 * S, 508 * S, "rgba(255,96,64,.28)", "rgba(255,96,64,.05)")
            : _winGreen ??= Vg(c, 424 * S, 508 * S, "rgba(150,255,214,.28)", "rgba(150,255,214,.05)");
        c.fillRect(266 * S, 424 * S, 232 * S, 84 * S);
        Color bar = Color.FromArgb(204, hot.R, hot.G, hot.B);
        for (int i = 0; i < 4; i++)
        {
            double x = (276 + i * 56) * S;
            Rect(c, x, 482 * S, 44 * S, 26 * S, "#0d1514");
            for (int j = 0; j < 9; j++)
            {
                double v = (Math.Sin(t * 2.4 + i * 2 + j * .9) * .5 + .5) * (.3 + cpu * .7);
                Rect(c, x + (3 + j * 4.4) * S, (504 - v * 18) * S, 3 * S, v * 18 * S, bar);
            }
        }
        Tech(c, 330 * S, 484 * S, .95, t, 0);
        Tech(c, 430 * S, 484 * S, .9, t, 2);
        Rect(c, 266 * S, 424 * S, 232 * S, 4 * S, "rgba(255,255,255,.12)");
        Rect(c, 380 * S, 424 * S, 4 * S, 84 * S, "#121716");
        // columna de energía
        double bw = (16 + en * 30) * pul * S, y0 = 184 * S, y1 = H - 184 * S;
        Glow(c, CX, CY, (210 + 190 * en) * S, hot, .34 + .3 * en);
        Ring(c, t, false, hot);
        var (soft, core) = alert ? _beamRed ??= Beams(c, Red) : _beamGreen ??= Beams(c, Green);
        c.save(); c.translate(CX, 0); c.scale(bw * 2.2, 1); c.fillStyle = soft; c.fillRect(-1, y0, 2, y1 - y0); c.restore();
        c.save(); c.translate(CX, 0); c.scale(bw, 1); c.fillStyle = core; c.fillRect(-1, y0, 2, y1 - y0); c.restore();
        for (int i = 0; i < 9; i++)
        {
            double k = (t * .5 + i / 9.0) % 1, y = Lerp(y1, y0, k);
            c.strokeStyle = Lienzo.Rgba(hot.R, hot.G, hot.B, .7 * Math.Sin(k * Math.PI)); c.lineWidth = 2.4 * S;
            c.beginPath(); c.ellipse(CX, y, (bw / S * 1.5 + 14) * S, 8 * S, 0, 0, TAU); c.stroke();
        }
        int na = (int)Math.Floor(cpu * 3 + ev * 7 + .5);
        Color spark = Color.FromArgb(230, hot.R, hot.G, hot.B);
        for (int i = 0; i < na; i++)
        {
            double a = (i * 2.4 + Math.Floor(t * 3) * 1.7) % TAU;
            Bolt(c, CX, CY + _arcs[i] * 60 * S, CX + Math.Cos(a) * RX * S, CY + Math.Sin(a) * RY * S, t, i, spark, 2.4);
        }
        Ring(c, t, true, hot);
        if (ev > 0)
        {
            for (int i = 0; i < 3; i++) Bolt(c, CX + (i - 1) * 40 * S, CY, CX + (i % 2 != 0 ? 1 : -1) * 326 * S, (120 + i * 190) * S, t, i + 9, Colors.White, 2.6);
            Rect(c, 0, 0, W, H, Lienzo.Rgba(hot.R, hot.G, hot.B, .16 * ev * pul));
        }
        Tech(c, CX - 300 * S, 640 * S, 1.25, t, 1);
        Tech(c, CX + 318 * S, 584 * S, 1.2, t, 3);
        foreach (var (x, y, r, v, f) in _dust)
        {
            double Y = ((y * H - t * v * S) % H + H) % H, X = x * W + Math.Sin(t * .5 + f) * 16 * S;
            Oval(c, X, Y, r * S, r * S, Lienzo.Rgba(hot.R, hot.G, hot.B, .18 + .22 * Math.Abs(Math.Sin(t + f))));
        }
    }
}
