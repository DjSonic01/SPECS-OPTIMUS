using System.Windows.Media;
using static Specs.Controls.Boceto;

namespace Specs.Controls;

/// <summary>Los habitantes de la caverna: hongos, caracol farolero y polilla.</summary>
internal sealed partial class TintaScene
{
    // ---------- hongos: las formas se arman una sola vez, en coordenadas propias ----------
    private const double Hh = 104;   // alto del pie

    private static readonly Trazado Stem = Make(p =>
    {
        p.moveTo(-11, 0); p.quadraticCurveTo(-4, -50, -8, -Hh); p.lineTo(8, -Hh); p.quadraticCurveTo(5, -50, 13, 0); p.closePath();
    });
    private static readonly Trazado Rings = Make(p =>
    {
        for (int i = 0; i < 5; i++) { p.moveTo(4 + i * .8, -12 - i * 17); p.lineTo(8 + i * .2, -20 - i * 17); }
    });
    private static readonly Trazado Gills = Make(p =>
    {
        for (int i = -6; i <= 6; i++) { p.moveTo(i * 1.4, -Hh + 2); p.lineTo(i * 7.2, -Hh + Math.Sqrt(Math.Max(0, 1 - Math.Pow(i / 6.8, 2))) * 11); }
    });
    private static readonly Trazado Cap = Make(p =>
    {
        p.moveTo(-50, -Hh); p.quadraticCurveTo(-46, -Hh - 56, 0, -Hh - 60); p.quadraticCurveTo(46, -Hh - 56, 50, -Hh); p.quadraticCurveTo(0, -Hh + 13, -50, -Hh); p.closePath();
    });
    private static readonly Trazado Dots = Make(p =>
    {
        foreach (var (x, y, r) in new[] { (-22.0, -26.0, 6.0), (4, -40, 8), (26, -20, 5), (-4, -16, 4) })
        {
            p.moveTo(x + r, -Hh + y);
            p.ellipse(x, -Hh + y, r, r * .72, 0, 0, TAU);
        }
    });
    private static readonly Trazado Shade = Make(p =>
    {
        for (int i = 0; i < 7; i++) { p.moveTo(38 - i * 3, -Hh - 8 - i * 6); p.lineTo(46 - i * 4, -Hh - 2 - i * 7); }
    });

    private static Trazado Make(Action<Trazado> draw)
    {
        var p = new Trazado();
        draw(p);
        return p;
    }

    /// <summary>Sombrero con laminillas; <paramref name="on"/> = brillo de 0 a 1.</summary>
    private void DrawShroom(Lienzo c, in Shroom m, double t, double on)
    {
        double y = FloorY(m.X) + 8 * S, k = m.K * S, sway = Math.Sin(t * .7 + m.P) * .025;
        bool warm = m.V != 0;
        var (r, g, b) = warm ? (255, 196, 110) : (126, 238, 214);
        c.save(); c.translate(m.X, y); c.rotate(m.B * .5 + sway); c.scale(k, k);
        c.strokeStyle = Ink; c.lineWidth = 2.6; c.fillStyle = warm ? "#d9c79c" : "#a9cdc3";
        c.fill(Stem); c.stroke(Stem);
        c.lineWidth = 1.2; c.stroke(Rings);
        if (on > .02)
        {
            // el halo es redondo: se pinta sin girar (mucho más rápido) en el lugar que le toca al sombrero
            double angle = m.B * .5 + sway, up = (6 - Hh) * k;
            c.restore();
            Glow(c, m.X - Math.Sin(angle) * up, y + Math.Cos(angle) * up, 150 * k, Color.FromRgb((byte)r, (byte)g, (byte)b), .62 * on, linear: true);
            c.save(); c.translate(m.X, y); c.rotate(angle); c.scale(k, k);
            c.strokeStyle = Ink;
        }
        c.fillStyle = Lienzo.Rgba(r, g, b, .35 + .65 * on);
        c.beginPath(); c.ellipse(0, -Hh, 48, 12, 0, 0, TAU); c.fill();
        c.lineWidth = 2.4; c.stroke();
        c.lineWidth = 1.1; c.stroke(Gills);
        c.fillStyle = warm ? "#a8472f" : "#2b6a78"; c.fill(Cap);
        c.lineWidth = 2.8; c.stroke(Cap);
        c.fillStyle = Lienzo.Rgba(r, g, b, .4 + .6 * on); c.fill(Dots);
        c.strokeStyle = "rgba(12,18,32,.55)"; c.lineWidth = 1.2; c.stroke(Shade);
        c.restore();
    }

    /// <summary>Recorre el suelo; el caparazón es un farol.</summary>
    private void Snail(Lienzo c, double t)
    {
        double x = W * 1.06 - t * 9 * S % (W * .86), y = FloorY(x) + 3 * S, q = Math.Sin(t * 2.2), k = 1.25 * S;
        Glow(c, x + 6 * k, y - 34 * k, 120 * k, Color.FromRgb(255, 206, 120), .5 + .08 * Math.Sin(t * 3));
        c.save(); c.translate(x, y); c.scale(k, k);
        c.strokeStyle = Ink; c.lineWidth = 2.4; c.lineJoin = "round";
        c.fillStyle = "#e7dcc0"; c.beginPath(); c.moveTo(46 + q * 3, 0); c.quadraticCurveTo(20, -10, -8, -10); c.quadraticCurveTo(-26, -14, -30 - q, -34);
        c.quadraticCurveTo(-40, -40, -46 - q, -28); c.quadraticCurveTo(-46, -4, -22, 0); c.closePath(); c.fill(); c.stroke();
        for (int d = 0; d <= 9; d += 9)
        {
            c.beginPath(); c.moveTo(-36 - q + d * .6, -36); c.quadraticCurveTo(-42 + d, -48, -46 + d * 1.4 - q, -54 + d * .3); c.stroke();
            c.fillStyle = Ink; c.beginPath(); c.arc(-46 + d * 1.4 - q, -55 + d * .3, 2.8, 0, TAU); c.fill();
        }
        c.fillStyle = "#8c3f2e"; c.beginPath(); c.ellipse(8, -32, 29, 27, 0, 0, TAU); c.fill(); c.stroke();
        c.fillStyle = "#ffd98a"; c.beginPath(); c.ellipse(8, -32, 17, 16, 0, 0, TAU); c.fill(); c.lineWidth = 1.8; c.stroke();
        c.beginPath(); c.moveTo(8, -48); c.lineTo(8, -16); c.moveTo(-9, -32); c.lineTo(25, -32); c.stroke();
        Rect(c, 2, -64, 12, 6, Ink);
        c.beginPath(); c.arc(8, -67, 5, Math.PI, TAU); c.stroke();
        c.restore();
    }

    private void Moth(Lienzo c, double t)
    {
        double e = t % 38 - 28;
        if (e < 0 || e > 9) return;
        double k = e / 9, x = Lerp(W * 1.12, W * .1, k), y = H * .34 + Math.Sin(k * 7) * 60 * S, f = Math.Abs(Math.Sin(t * 5)), z = 1.5 * S;
        Glow(c, x, y, 260 * S, Color.FromRgb(200, 236, 255), .38 * Math.Sin(k * Math.PI));
        c.save(); c.translate(x, y); c.rotate(-.14 + Math.Sin(k * 7 + 1) * .12); c.scale(z, z);
        c.strokeStyle = Ink; c.lineWidth = 2;
        foreach (double s in (ReadOnlySpan<double>)[1, .82])
        {
            c.fillStyle = s == 1 ? "#cfe6ee" : "#f3efe0";
            c.beginPath(); c.moveTo(0, 0); c.quadraticCurveTo(-14 * s, -96 * f * s - 6, 52 * s, -88 * f * s - 8); c.quadraticCurveTo(66 * s, -34 * f, 6, 2); c.closePath(); c.fill(); c.stroke();
            c.beginPath(); c.moveTo(4, 2); c.quadraticCurveTo(46 * s, 4 - 20 * f, 58 * s, 34 - 26 * f); c.quadraticCurveTo(26, 34 - 10 * f, 0, 4); c.closePath(); c.fill(); c.stroke();
        }
        c.fillStyle = "#e2a33f"; c.beginPath(); c.ellipse(26, -46 * f - 4, 7, 7 * f + 1, 0, 0, TAU); c.fill(); c.stroke();
        c.fillStyle = "#ece4cf"; c.beginPath(); c.ellipse(4, 2, 22, 7, .06, 0, TAU); c.fill(); c.stroke();
        c.lineWidth = 1.6; c.beginPath(); c.moveTo(-17, -2); c.quadraticCurveTo(-30, -14, -40, -13); c.moveTo(-17, 0); c.quadraticCurveTo(-32, -6, -42, -3); c.stroke();
        c.restore();
    }
}
