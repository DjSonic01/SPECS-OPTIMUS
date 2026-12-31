using Specs.Core;
using static Specs.Controls.Boceto;

namespace Specs.Controls;

/// <summary>Cómic Moderno: una historieta de los 90 para acá, con viñetas en diagonal, lluvia y energía que crece con el uso de la
/// PC. Los puntos son de una página de 2576 × 1455.</summary>
internal sealed class ComicModernoScene : HistorietaScene
{
    private const string Cyan = "#6ff0ff", White = "#ffffff", Orange = "#ff9a3c", Deep = "#0a4a66";

    private static readonly double[]
        Ciudad = [16, 23, 858, 23, 788, 382, 16, 442], Heroina = [882, 23, 1641, 23, 1651, 430, 1344, 926, 920, 936, 912, 858, 760, 858, 840, 384, 810, 376],
        Ojos = [1666, 23, 2560, 23, 2560, 402, 1672, 434], Moto = [16, 470, 817, 402, 740, 858, 16, 878],
        Estallido = [1648, 462, 2009, 446, 1930, 950, 1384, 898], Bruto = [16, 900, 892, 884, 900, 948, 766, 1437, 16, 1437],
        Golpe = [922, 955, 1344, 944, 1925, 975, 1858, 1437, 790, 1437], Detective = [2032, 442, 2560, 424, 2560, 1437, 1882, 1437];

    private static readonly double[][] OpenAir = [Ciudad, Heroina, Bruto, Detective];

    private static readonly Burst Boom = new(Star(16, 170, 300, 31), "#0b2a4a", "#27d3f5", White, 128, 760, 580);

    private readonly (double X, double Y, double V, double L)[] _rain = new (double, double, double, double)[90];

    public ComicModernoScene() : base("comic-moderno.png", 2576, 1455, "Knewave", "Comic Neue")
    {
        Ink = "#05060c";
        var r = new Rng(77);
        for (int i = 0; i < _rain.Length; i++) _rain[i] = (r.Next(0, 2800), r.Next(0, 1455), r.Next(1100, 1800), r.Next(34, 90));
    }

    public override void Draw(Lienzo c, double w, double h, double t)
    {
        double u = Load.Cpu, amp = .85 + u * .3, tr = Math.Sin(t * 38), power = .35 + u * .65, pulse = .5 + .5 * Math.Sin(t * (2.2 + 1.4));
        var energy = Lienzo.Rgba(70, 225, 255);
        EnPagina(c);

        // tormenta: un relámpago suave cada tanto, nunca más de uno por vez
        double s = t % 8.5, flash = s < .9 ? Math.Pow(1 - s / .9, 2) : 0;
        c.save(); Recortar(c, Ciudad);
        if (flash > .01) { Glow(c, 500, 130, 620, Lienzo.Rgba(205, 220, 255), .55 * flash); }
        c.restore();
        if (s > .5 && s < 3) Grito(c, L.T("¡KRAKOOM!"), 300, 330, 78 * amp, White, -.1);

        // la moto
        Mover(c, Moto, Math.Sin(t * 19) * 2.2, Math.Sin(t * 27) * 2, 1.02 + .012 * Math.Sin(t * 1.4), 430, 640);
        c.save(); Recortar(c, Moto);
        Glow(c, 466, 586, 190, Lienzo.Rgba(190, 245, 255), .5 + .12 * Math.Sin(t * 13));
        c.strokeStyle = Lienzo.Rgba(255, 255, 255, .4); c.lineWidth = 4; c.beginPath();
        for (int i = 0; i < 9; i++)
        {
            double k = (t * 1.6 + i * .37) % 1, a = i * .71 + .2, r0 = 250 + k * 420;
            c.moveTo(466 + Math.Cos(a) * r0, 600 + Math.Sin(a) * r0 * .7); c.lineTo(466 + Math.Cos(a) * (r0 + 70), 600 + Math.Sin(a) * (r0 + 70) * .7);
        }
        c.stroke(); c.restore();
        if ((t + 3) % 7 < 3) Grito(c, L.T("¡VRRROOOM!"), 580, 815, 72 * amp, Orange, -.08 + tr * .01);

        // los guantes laten con el uso
        c.save(); Recortar(c, Heroina);
        Glow(c, 962, 650, 210, energy, power * (.45 + .25 * pulse)); Glow(c, 1350, 632, 200, energy, power * (.45 + .25 * pulse));
        c.restore();
        c.save(); Recortar(c, Ojos);
        double look = power * (.28 + .2 * Math.Sin(t * 1.7));
        Glow(c, 1860, 262, 150, energy, Math.Max(0, look)); Glow(c, 2382, 264, 150, energy, Math.Max(0, look));
        c.restore();

        // estallido y puño
        Mover(c, Estallido, 0, 0, 1.03 + .05 * pulse * power, 1722, 706);
        double z = t % 6, zap = z < .2 ? Sm(z / .2) * 1.12 : z < .32 ? 1.12 - (z - .2) : z > 2.6 ? 1 - Sm((z - 2.6) / .3) : 1;
        if (z < 2.9) Grito(c, ((int)(t / 6) % 3) switch { 0 => L.T("¡ZRAAAK!"), 1 => L.T("¡FZZZT!"), _ => L.T("¡SHOOOM!") }, 1712, 706, 118 * zap * amp, Cyan, -.14 + tr * .008);
        double g = t % 4.5 / 4.5, hit = g < .09 ? Sm(g / .09) : g < .45 ? 1 : 1 - Sm((g - .45) / .55);
        Mover(c, Golpe, 0, 0, 1.005 + hit * .06, 1220, 1240);
        c.save(); Recortar(c, Golpe);
        Glow(c, 1210, 1230, 330, energy, power * .45 * (.4 + .6 * hit));
        c.restore();
        if (g > .07 && g < .55) Grito(c, L.T("¡KRAK!"), 1690, 1360, 104 * amp * (g < .13 ? (g - .07) / .06 : 1), Orange, .06);

        // el bruto: con mucho uso, se sacude
        if (u > .55) Mover(c, Bruto, tr * 4 * u, Math.Sin(t * 31) * 3 * u, 1.02, 440, 1150);
        if (u > .8 || (t + 5) % 10 < 3) Grito(c, L.T("¡GRAAAH!"), 250, 1392, 84 * amp * (1 + .03 * tr), White, -.05);

        // lluvia: cada gota se dibuja solo si entra entera en una viñeta a cielo abierto (recortar la zona cuesta mucho más)
        c.strokeStyle = Lienzo.Rgba(190, 220, 255, .34); c.lineWidth = 2.4; c.beginPath();
        foreach (var (x, y, v, len) in _rain)
        {
            double yy = (y + t * v) % 1560 - 90, xx = x - yy * .22, xe = xx - len * .22, ye = yy + len;
            foreach (var p in OpenAir)
                if (Dentro(p, xx, yy) && Dentro(p, xe, ye)) { c.moveTo(xx, yy); c.lineTo(xe, ye); break; }
        }
        c.stroke();

        Tableta(c, t);
        Dialogos(c, t);
        c.restore();

        double e = t % 38 - 30;
        if (e > 0 && e < 4.6)
        {
            double k = e < .3 ? Sm(e / .3) * 1.12 : e < .42 ? 1.12 - (e - .3) : e > 4 ? 1 - Sm((e - 4) / .6) : 1 + .01 * tr;
            for (int i = 0; i < 3; i++)
            {
                double q = Clamp(e * .55 - i * .16, 0, 1);
                if (q is <= 0 or >= 1) continue;
                c.globalAlpha = (1 - q) * .7; c.strokeStyle = Cyan; c.lineWidth = 14 * S * (1 - q) + 1;
                c.beginPath(); c.ellipse(w * .6, h * .55, q * w * .7, q * w * .52, 0, 0, Math.Tau); c.stroke();
            }
            c.globalAlpha = 1;
            Explotar(c, w * .6, h * .55, k * S, -.08 + .02 * Math.Sin(t * 3), Boom, u > .8 ? L.T("¡SOBRECARGA!") : L.T("¡BA-DOOOM!"));
        }
    }

    private static bool Dentro(double[] p, double x, double y)
    {
        bool inside = false;
        for (int i = 0, j = p.Length - 2; i < p.Length; j = i, i += 2)
            if (p[i + 1] > y != p[j + 1] > y && x < (p[j] - p[i]) * (y - p[i + 1]) / (p[j + 1] - p[i + 1]) + p[i]) inside = !inside;
        return inside;
    }

    /// <summary>La tableta del detective muestra las barras de uso de la PC.</summary>
    private void Tableta(Lienzo c, double t)
    {
        (string Name, double? Value)[] bars = [("CPU", Load.Cpu), ("RAM", Load.Ram), ("GPU", Load.Gpu)];
        c.save(); c.transform(256 / 256.0, 6 / 256.0, -26 / 226.0, 1, 2192, 1110);   // sigue la inclinación de la tableta
        Glow(c, 128, 113, 230, Lienzo.Rgba(90, 230, 255), .2 + .05 * Math.Sin(t * 5));
        for (int i = 0; i < 3; i++)
        {
            double y = 28 + i * 45;
            c.textAlign = "left"; c.textBaseline = "middle"; c.font = Fuente("Comic Neue", 24); c.fillStyle = "#eaffff";
            c.fillText(bars[i].Name, 22, y);
            c.textAlign = "right"; c.fillText(bars[i].Value is { } v ? L.F("{0} %", Entero(v * 100)) : L.T("n/d"), 238, y);
            c.fillStyle = Lienzo.Rgba(2, 30, 48, .55); c.fillRect(22, y + 14, 216, 11);
            if (bars[i].Value is { } value) { c.fillStyle = value > .85 ? Orange : Cyan; c.fillRect(22, y + 14, 216 * Clamp(value, 0, 1), 11); }
        }
        c.restore();
    }

    private void Dialogos(Lienzo c, double t)
    {
        double j = t % 12, u = Load.Cpu;
        bool heat = j >= 6 && Load.CpuTempC is not null, alarm = heat ? Load.Temp > .8 : u > .85;
        string data = heat ? $"{Entero(Load.CpuTempC!.Value)} °C" : L.F("{0} %", Entero(u * 100));
        string end = heat ? alarm ? L.T("Esto quema.") : Load.Temp > .5 ? L.T("Se puso tibio.") : L.T("Ni transpiro.")
            : alarm ? L.T("Es el límite.") : u > .55 ? L.T("Ahora sí.") : L.T("Recién empiezo.");
        Globo(c, [data, end.ToUpper(L.Culture)], j % 6, 0, 36, 244, 1478, 128, Ink, alarm ? "#d0341c" : Deep);

        string[] clue = ((int)(t / 11) % 4) switch
        {
            0 => [L.T("Algo arranca"), L.T("con Windows y"), L.T("no lo invité.")],
            1 => [L.T("Archivos dobles."), L.T("Alguien no quiso"), L.T("elegir.")],
            2 => [L.T("El disco guarda"), L.T("secretos."), L.T("Hay que mirarlo.")],
            _ => [L.T("Sin copia"), L.T("de seguridad,"), L.T("no hay caso.")],
        };
        Globo(c, clue.Select(x => x.ToUpper(L.Culture)).ToArray(), t % 11, -1, 31, 262, 2375, 540, Ink, Ink);
    }

    /// <summary>Letras de aerosol: contorno negro grueso, otro claro y relleno.</summary>
    protected override void Letras(Lienzo c, string text, double size, string color, double max = double.MaxValue)
    {
        c.save();
        c.font = Fuente("Knewave", size);
        double width = c.measureText(text);
        if (width > max) { size *= max / width; c.font = Fuente("Knewave", size); }
        c.textAlign = "center"; c.textBaseline = "middle"; c.lineJoin = "round"; c.strokeStyle = Ink; c.fillStyle = Ink;
        c.lineWidth = size * .26; c.strokeText(text, size * .05, size * .07); c.fillText(text, size * .05, size * .07); c.strokeText(text, 0, 0);
        c.fillStyle = color; c.fillText(text, 0, 0);
        c.restore();
    }
}
