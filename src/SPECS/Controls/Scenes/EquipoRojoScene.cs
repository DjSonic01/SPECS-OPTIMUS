using System.Windows.Media;
using Specs.Core;
using static Specs.Controls.Boceto;

namespace Specs.Controls;

/// <summary>Equipo Rojo: refrigeración líquida a la vista, con un depósito de líquido rojo, caños rígidos y aros de luz.</summary>
internal sealed class EquipoRojoScene : EquipoScene
{
    private const string Font = "Russo One";
    private readonly (double X, double V, double P, double R)[] _bubbles = new (double, double, double, double)[26];

    // caños: puntos por los que pasa el líquido
    private static readonly double[][] Pipes =
    [
        [452, 700, 452, 770, 640, 770],                       // del depósito a la placa de video
        [980, 566, 980, 486, 900, 486, 900, 404],            // de la placa al procesador
        [790, 150, 790, 60, 452, 60, 452, 118],               // del procesador al depósito
    ];

    public EquipoRojoScene()
    {
        LedHex = "#ff3b30"; LedSoft = "#ffb3a6"; Led = Color.FromRgb(255, 52, 40);
        Fans = [new(872, 690, 118, 9, Air.Gpu), new(1378, 690, 118, 9, Air.Gpu, -1), new(1432, 150, 112, 9, Air.Case), new(1432, 418, 112, 9, Air.Case)];
        var r = new Rng(59);
        for (int i = 0; i < _bubbles.Length; i++) _bubbles[i] = (r.Next(-36, 36), r.Next(40, 110), r.Next(0, 500), r.Next(2, 6.5));
    }

    protected override void Case(Lienzo c)
    {
        Rect(c, 0, 0, W, H, Hg(c, 0, W, "#1a1315", "#150f11", "#1d1416"));
        // chapa cepillada con pasacables
        var r = new Rng(12);
        for (int i = 0; i < 210; i++) { c.fillStyle = Lienzo.Rgba(255, 230, 225, r.Next(.004, .02)); c.fillRect(0, r.Next(0, H), W, r.Next(1, 3)); }
        for (int i = 0; i < 5; i++) { c.beginPath(); c.ellipse(262, 130 + i * 160, 22, 58, 0, 0, Math.Tau); c.fillStyle = "#050304"; c.fill(); c.strokeStyle = "#3a2b2d"; c.lineWidth = 5; c.stroke(); }
        // placa madre
        Rect(c, 600, 20, 640, 800, Vg(c, 20, 820, "#171214", "#0f0b0c")); c.strokeStyle = "#33262a"; c.lineWidth = 2; c.strokeRect(600, 20, 640, 800);
        Board(c, 604, 24, 1236, 816, 23, "#4a2023", "#7a3a3a");
        Poly(c, [640, 40, 960, 40, 940, 112, 664, 112], Vg(c, 40, 112, "#57494b", "#1f1719")); Fins(c, 668, 48, 268, 56, true, "#5c4d50", "#241b1d");
        Poly(c, [622, 130, 688, 150, 688, 392, 622, 412], Hg(c, 622, 688, "#4e4143", "#1c1517"));
        Sticks(c, 1030, 120, 30, 316, 45, 4);
        // bloque del procesador
        Round(c, 706, 150, 270, 250, 26, "#080506"); Round(c, 714, 158, 254, 234, 22, Vg(c, 158, 392, "#6a595c", "#2a2022", "#120d0e"));
        Round(c, 740, 184, 202, 182, 14, "#0a0607");
        foreach (var (x, y) in new[] { (730.0, 174.0), (952, 174), (730, 376), (952, 376) }) { Oval(c, x, y, 8, 8, "#8c7a7d"); Oval(c, x, y, 4, 4, "#1a1314"); }

        // ventiladores del frente
        Round(c, 1296, 14, 272, 272, 20, Vg(c, 14, 286, "#2a2022", "#100b0c")); Round(c, 1296, 282, 272, 272, 20, Vg(c, 282, 554, "#2a2022", "#100b0c"));
        Well(c, Fans[2], "#4d3d40"); Well(c, Fans[3], "#4d3d40");

        // depósito: tapas y vidrio
        Round(c, 386, 100, 132, 44, 10, Vg(c, 100, 144, "#87767a", "#3a2e31", "#171112")); Round(c, 380, 640, 144, 72, 12, Vg(c, 640, 712, "#87767a", "#3a2e31", "#171112"));
        Rect(c, 398, 144, 108, 496, "#1d0506");
        foreach (var p in Pipes) Pipe(c, p, "#140304", 34, "#4e0b0b", 27);
        foreach (var (x, y, horizontal) in new[] { (452.0, 112.0, false), (452, 716, false), (640, 770, true), (980, 562, false), (900, 408, false), (790, 154, false) })
            if (horizontal) Round(c, x - 16, y - 25, 32, 50, 7, Vg(c, y - 25, y + 25, "#a59498", "#4b3c3f", "#1e1618")); else Round(c, x - 25, y - 16, 50, 32, 7, Hg(c, x - 25, x + 25, "#a59498", "#4b3c3f", "#1e1618"));

        // placa de video de formas redondas
        Round(c, 634, 582, 936, 268, 60, Lienzo.Rgba(0, 0, 0, .55));
        Round(c, 640, 560, 924, 262, 56, Vg(c, 560, 822, "#57484b", "#2a2023", "#130e0f"));
        Round(c, 652, 572, 900, 238, 48, Vg(c, 572, 810, "#322629", "#171113"));
        Round(c, 1012, 590, 226, 202, 26, Vg(c, 590, 792, "#4a3c3f", "#1d1517")); Round(c, 1024, 602, 202, 178, 18, "#090506");
        Well(c, Fans[0], "#6a585c"); Well(c, Fans[1], "#6a585c");
        Rect(c, 0, 858, W, 42, Vg(c, 858, 900, "#2a1f21", "#0c0809")); c.fillStyle = Lienzo.Rgba(255, 255, 255, .13); c.fillRect(0, 858, W, 2);
        Glass(c);
    }

    protected override void Live(Lienzo c, double t, double boost)
    {
        double gpu = Load.Gpu ?? 0, cpu = Clamp(Load.Cpu, 0, 1), glow = .55 + .12 * Math.Sin(t * 1.4) + .3 * Math.Max(cpu, boost);
        // líquido del depósito
        Rect(c, 402, 158, 100, 482, Hg(c, 402, 502, "#7d0f0c", "#ff4a38", "#ff7a62", "#d42a20", "#6d0b0a"));
        c.save(); c.beginPath(); c.rect(402, 158, 100, 482); c.clip();
        Oval(c, 452, 158 + Math.Sin(t * 2) * 1.5, 50, 7, "#ff9a86");
        for (int i = 0; i < 9; i++)   // espiral de luz
        {
            double y = 158 + (i * 60 + Flow * 40) % 540;
            c.strokeStyle = Lienzo.Rgba(255, 214, 200, .32); c.lineWidth = 7; c.beginPath(); c.ellipse(452, y, 44, 15, -.12, 0, Math.PI); c.stroke();
        }
        c.fillStyle = Lienzo.Rgba(255, 235, 228, .6);
        foreach (var (x, v, p, r) in _bubbles) { double y = 640 - (p + Flow * v * 1.6) % 500; c.beginPath(); c.arc(452 + x + Math.Sin(y * .05 + p) * 4, y, r, 0, Math.Tau); c.fill(); }
        c.restore();
        c.fillStyle = Lienzo.Rgba(255, 255, 255, .24); c.fillRect(412, 162, 9, 474); c.fillStyle = Lienzo.Rgba(255, 255, 255, .1); c.fillRect(488, 162, 5, 474);
        c.save(); c.translate(452, 400); c.scale(.42, 1); Glow(c, 0, 0, 380, Led, .34 * glow); c.restore();

        // líquido que corre por los caños
        foreach (var p in Pipes)
        {
            Pipe(c, p, "#c2261c", 19, "#ff5a45", 10);
            c.save(); c.lineCap = "round"; c.setLineDash(26, 74); c.lineDashOffset = -Flow * 95;
            Corner(c, p); c.strokeStyle = Lienzo.Rgba(255, 222, 210, .75); c.lineWidth = 6; c.stroke(); c.restore();
        }

        // procesador
        Glow(c, 841, 275, 190, Led, .3 * glow);
        c.fillStyle = Lienzo.Rgba(255, 60, 46, .16); for (int i = 0; i < 17; i++) c.fillRect(750 + i * 11, 194, 4, 162);
        Text(c, "CPU", Font, 26, 841, 214, LedSoft); Text(c, Pct(Load.Cpu), Font, 56, 841, 270, "#ffffff"); Text(c, Deg(Load.CpuTempC), Font, 28, 841, 328, LedSoft);
        Lit(c, 1030, 120, 30, 316, 45, 4, t, boost);
        Text(c, "RAM " + Pct(Load.Ram), Font, 24, 1112, 474, "#ffffff", max: 200);

        // placa de video: aros con una estela que gira y pantalla central
        Ring(c, 872, 690, 124, t, gpu, boost); Ring(c, 1378, 690, 124, -t, gpu, boost);
        Ring(c, 1432, 150, 118, t * .7, cpu, boost); Ring(c, 1432, 418, 118, -t * .7, cpu, boost);
        Glow(c, 1125, 690, 170, Led, .26 * glow);
        Text(c, L.T("Gráficos").ToUpper(L.Culture), Font, 22, 1125, 628, LedSoft, max: 180); Text(c, Pct(Load.Gpu), Font, 54, 1125, 686, "#ffffff", max: 184); Text(c, Deg(Load.GpuTempC), Font, 28, 1125, 746, LedSoft);
        Rect(c, 700, 566, 804, 3, Lienzo.Rgba(255, 70, 56, .5 + .4 * boost));
        c.save(); c.translate(1040, 862); c.scale(1, .1); Glow(c, 0, 0, 640, Led, .34 * glow); c.restore();
    }

    private void Ring(Lienzo c, double x, double y, double r, double t, double use, double boost)
    {
        c.lineCap = "round"; c.lineWidth = 6; c.strokeStyle = Lienzo.Rgba(255, 59, 48, .42 + .3 * Math.Max(use, boost));
        c.beginPath(); c.arc(x, y, r, 0, Math.Tau); c.stroke();
        double a = t * (.8 + 2.4 * boost);
        for (int i = 0; i < 5; i++)
        {
            c.strokeStyle = Lienzo.Rgba(255, 214, 204, .9 - i * .17); c.lineWidth = 6 - i * .6;
            c.beginPath(); double b = a - Math.Sign(t) * i * .16; c.arc(x, y, r, Math.Min(b, b - Math.Sign(t) * .17), Math.Max(b, b - Math.Sign(t) * .17)); c.stroke();
        }
        c.lineCap = "butt";
        Glow(c, x + Math.Cos(a) * r, y + Math.Sin(a) * r, 46, Led, .6);
    }

    private static void Round(Lienzo c, double x, double y, double w, double h, double r, Estilo f)
    {
        c.beginPath(); c.moveTo(x + r, y);
        c.lineTo(x + w - r, y); c.quadraticCurveTo(x + w, y, x + w, y + r); c.lineTo(x + w, y + h - r); c.quadraticCurveTo(x + w, y + h, x + w - r, y + h);
        c.lineTo(x + r, y + h); c.quadraticCurveTo(x, y + h, x, y + h - r); c.lineTo(x, y + r); c.quadraticCurveTo(x, y, x + r, y); c.closePath();
        c.fillStyle = f; c.fill();
    }

    /// <summary>Recorrido con las esquinas redondeadas, como los caños rígidos doblados.</summary>
    private static void Corner(Lienzo c, double[] p)
    {
        const double r = 34;
        c.beginPath(); c.moveTo(p[0], p[1]);
        for (int i = 2; i < p.Length - 2; i += 2)
        {
            double ax = p[i - 2] - p[i], ay = p[i - 1] - p[i + 1], bx = p[i + 2] - p[i], by = p[i + 3] - p[i + 1], la = Math.Sqrt(ax * ax + ay * ay), lb = Math.Sqrt(bx * bx + by * by);
            double q = Math.Min(r, Math.Min(la, lb) / 2);
            c.lineTo(p[i] + ax / la * q, p[i + 1] + ay / la * q);
            c.quadraticCurveTo(p[i], p[i + 1], p[i] + bx / lb * q, p[i + 1] + by / lb * q);
        }
        c.lineTo(p[^2], p[^1]);
    }

    private static void Pipe(Lienzo c, double[] p, string edge, double wide, string core, double narrow)
    {
        Corner(c, p); c.strokeStyle = edge; c.lineWidth = wide; c.stroke(); c.strokeStyle = core; c.lineWidth = narrow; c.stroke();
    }
}
