using System.Windows.Media;
using Specs.Core;
using static Specs.Controls.Boceto;

namespace Specs.Controls;

/// <summary>Equipo Verde: una placa de video larga, de líneas angulosas y tres ventiladores, sobre una placa madre negra.</summary>
internal sealed class EquipoVerdeScene : EquipoScene
{
    private const string Font = "Oxanium";
    private readonly (double X, double Y, double V, double L)[] _air = new (double, double, double, double)[34];

    public EquipoVerdeScene()
    {
        LedHex = "#8dff3a"; LedSoft = "#c9ff9a"; Led = Color.FromRgb(120, 255, 50);
        Fans = [new(530, 652, 128, 11, Air.Gpu), new(930, 652, 128, 11, Air.Gpu, -1), new(1330, 652, 128, 11, Air.Gpu), new(1392, 214, 150, 9, Air.Case)];
        var r = new Rng(41);
        for (int i = 0; i < _air.Length; i++) _air[i] = (r.Next(0, 1700), r.Next(30, 470), r.Next(60, 130), r.Next(16, 60));
    }

    protected override void Case(Lienzo c)
    {
        Rect(c, 0, 0, W, H, Vg(c, 0, H, "#0c1210", "#101815", "#080b0a"));
        Board(c, 250, 0, 1210, 860, 7, "#1c3a2b", "#3d6a51");
        // disipadores de la placa madre
        Fins(c, 470, 16, 430, 84, true, "#3b4642", "#141a18"); Fins(c, 392, 40, 78, 330, false, "#36413d", "#121816");
        Poly(c, [470, 100, 900, 100, 880, 116, 490, 116], "#0a0d0c");
        // tubos de la refrigeración
        foreach (double d in new[] { 0.0, 52 })
        {
            c.lineCap = "round";
            c.beginPath(); c.moveTo(720 + d, 190); c.bezierCurveTo(760 + d, 90, 900 + d, 90, 960 + d, -40);
            c.strokeStyle = "#040606"; c.lineWidth = 40; c.stroke(); c.strokeStyle = "#1a201e"; c.lineWidth = 33; c.stroke();
            c.strokeStyle = Lienzo.Rgba(150, 175, 165, .22); c.lineWidth = 5; c.stroke();
        }
        c.lineCap = "butt";
        // bomba con pantalla
        Oval(c, 690, 250, 136, 136, "#050706"); Oval(c, 690, 250, 128, 128, Vg(c, 122, 378, "#4b5753", "#1b211f", "#0b0e0d"));
        Oval(c, 690, 250, 112, 112, "#040605");
        Sticks(c, 968, 62, 30, 340, 46, 4);
        // disco M.2
        Rect(c, 520, 410, 330, 46, Vg(c, 410, 456, "#333d39", "#151b19")); c.fillStyle = Lienzo.Rgba(255, 255, 255, .1); c.fillRect(520, 410, 330, 2);
        for (int i = 0; i < 9; i++) Poly(c, [560 + i * 30, 456, 575 + i * 30, 410, 583 + i * 30, 410, 568 + i * 30, 456], "#0d1210");
        // cables trenzados
        for (int i = 0; i < 9; i++)
        {
            double x = 1168 + i * 7.4;
            c.beginPath(); c.moveTo(x, -10); c.bezierCurveTo(x + 6, 180, x - 26, 300, x - 8, 470);
            c.strokeStyle = i % 3 == 1 ? "#2f7a1e" : "#1a201e"; c.lineWidth = 6.4; c.stroke();
            c.strokeStyle = Lienzo.Rgba(255, 255, 255, .1); c.lineWidth = 1.4; c.stroke();
        }
        // ventilador del gabinete
        Rect(c, 1226, 48, 332, 332, Vg(c, 48, 380, "#222a27", "#0e1211")); Well(c, Fans[3], "#36413d", true);

        // piso y fuente
        Rect(c, 0, 846, W, 54, Vg(c, 846, 900, "#1b2220", "#0a0d0c")); c.fillStyle = Lienzo.Rgba(255, 255, 255, .12); c.fillRect(0, 846, W, 2);
        c.fillStyle = "#070909";
        for (int i = 0; i < 74; i++) for (int j = 0; j < 2; j++) { c.beginPath(); c.arc(430 + i * 15 + j * 7.5, 866 + j * 15, 4.6, 0, Math.Tau); c.fill(); }

        // placa de video
        c.save(); c.translate(0, 26); Poly(c, [270, 540, 340, 470, 1540, 470, 1590, 520, 1590, 790, 1530, 846, 350, 846, 270, 780], Lienzo.Rgba(0, 0, 0, .5)); c.restore();
        Poly(c, [320, 462, 1548, 462, 1520, 502, 352, 502], Vg(c, 462, 502, "#28302d", "#0e1211"));
        c.fillStyle = Lienzo.Rgba(255, 255, 255, .16); c.fillRect(320, 462, 1228, 2);
        double[] body = [276, 548, 338, 502, 1530, 502, 1586, 546, 1586, 764, 1530, 812, 352, 812, 276, 750];
        Poly(c, body, Vg(c, 502, 812, "#353f3b", "#1b2220", "#0c100f"));
        Path(c, body); c.strokeStyle = Lienzo.Rgba(190, 215, 205, .2); c.lineWidth = 2; c.stroke();
        // facetas entre los ventiladores
        foreach (double x in new[] { 730.0, 1130 })
        {
            Poly(c, [x - 78, 502, x + 78, 502, x + 22, 600, x + 22, 706, x + 78, 812, x - 78, 812, x - 22, 706, x - 22, 600], Vg(c, 502, 812, "#49544f", "#202825", "#131816"));
            Poly(c, [x - 22, 600, x + 22, 600, x + 22, 706, x - 22, 706], "#0c100e");
            Line(c, [x - 78, 502, x - 22, 600, x - 22, 706, x - 78, 812], Lienzo.Rgba(210, 235, 225, .22), 2);
        }
        Poly(c, [276, 548, 338, 502, 400, 502, 366, 600, 366, 710, 404, 812, 352, 812, 276, 750], Vg(c, 502, 812, "#424d48", "#151b19"));
        Poly(c, [1586, 546, 1530, 502, 1462, 502, 1494, 600, 1494, 710, 1458, 812, 1530, 812, 1586, 764], Vg(c, 502, 812, "#424d48", "#151b19"));
        for (int i = 0; i < 3; i++) Well(c, Fans[i], "#4a5651");
        // contactos dorados y conector
        Rect(c, 560, 812, 330, 10, "#b8963c"); c.fillStyle = "#3b2f10"; for (int i = 0; i < 40; i++) c.fillRect(562 + i * 8.2, 812, 2, 10);
        Glass(c);
    }

    protected override void Live(Lienzo c, double t, double boost)
    {
        double gpu = Load.Gpu ?? 0, breath = .62 + .14 * Math.Sin(t * 1.6) + .24 * Math.Max(gpu, boost);
        // tiras de luz de la placa
        c.lineJoin = "round"; c.globalAlpha = Math.Min(1, breath + .1);
        foreach (double x in new[] { 730.0, 1130 })
        {
            Line(c, [x - 60, 520, x - 10, 606, x - 10, 700, x - 60, 794], LedHex, 5);
            Line(c, [x + 60, 520, x + 10, 606, x + 10, 700, x + 60, 794], LedHex, 5);
        }
        Line(c, [300, 740, 300, 560, 352, 520], LedHex, 5); Line(c, [1562, 752, 1562, 560, 1512, 520], LedHex, 5);
        c.globalAlpha = 1;
        foreach (double x in new[] { 730.0, 1130 }) Glow(c, x, 653, 150, Led, .3 * breath);
        Glow(c, 312, 640, 150, Led, .22 * breath); Glow(c, 1552, 640, 150, Led, .22 * breath);
        // una onda recorre el borde de la placa
        for (int i = 0; i < 2; i++)
        {
            double k = (t * (.13 + .22 * boost) + i * .5) % 1, x = 330 + k * 1210;
            c.save(); c.beginPath(); c.rect(322, 462, 1224, 40); c.clip(); Glow(c, x, 500, 120, Led, .8); c.restore();
            Glow(c, x, 500, 40, Lienzo.Rgba(230, 255, 210), .8);
        }
        Rect(c, 352, 499, 1168, 3, Lienzo.Rgba(120, 255, 50, .55 + .3 * boost));

        string name = L.T("Gráficos").ToUpper(L.Culture);
        Text(c, name, Font, 25, 420, 482, LedSoft, "left"); Text(c, Pct(Load.Gpu), Font, 27, 930, 482, "#ffffff"); Text(c, Deg(Load.GpuTempC), Font, 25, 1448, 482, LedSoft, "right");

        // pantalla de la bomba: el procesador
        double cpu = Clamp(Load.Cpu, 0, 1), a0 = Math.PI * .75, span = Math.PI * 1.5;
        c.lineCap = "round"; c.lineWidth = 11;
        c.strokeStyle = "#18231d"; c.beginPath(); c.arc(690, 250, 92, a0, a0 + span); c.stroke();
        c.strokeStyle = cpu > .85 ? "#ffb13a" : LedHex; c.beginPath(); c.arc(690, 250, 92, a0, a0 + Math.Max(.02, span * cpu)); c.stroke(); c.lineCap = "butt";
        Glow(c, 690, 250, 170, Led, .13 + .1 * cpu);
        Text(c, "CPU", Font, 24, 690, 206, LedSoft); Text(c, Pct(Load.Cpu), Font, 50, 690, 252, "#ffffff"); Text(c, Deg(Load.CpuTempC), Font, 25, 690, 302, LedSoft);

        Lit(c, 968, 62, 30, 340, 46, 4, t, boost);
        Text(c, "RAM " + Pct(Load.Ram), Font, 24, 1052, 440, "#ffffff", max: 190);

        // luz del ventilador del gabinete y del piso
        c.strokeStyle = Lienzo.Rgba(120, 255, 50, .5 + .3 * boost); c.lineWidth = 4; c.beginPath(); c.arc(1392, 214, 157, 0, Math.Tau); c.stroke();
        c.save(); c.translate(930, 850); c.scale(1, .1); Glow(c, 0, 0, 720, Led, .3 * breath); c.restore();

        // el aire entra por la derecha
        c.lineWidth = 1.6; c.strokeStyle = Lienzo.Rgba(200, 255, 170, .2 + .2 * boost); c.beginPath();
        foreach (var (x, y, v, len) in _air)
        {
            double xx = 1650 - (1650 - x + Flow * v * 5) % 1750, yy = y + Math.Sin(xx * .006 + y) * 14;
            c.moveTo(xx, yy); c.lineTo(xx + len, yy + Math.Cos(xx * .006 + y) * len * .08);
        }
        c.stroke();
    }
}
