using Specs.Core;
using static Specs.Controls.Boceto;

namespace Specs.Controls;

/// <summary>Cómic Pop: una historieta de los años 60. Los puntos son de una página de 1376 × 774.</summary>
internal sealed class ComicScene() : HistorietaScene("comic-pop.png", 1376, 774, "Bangers", "Bangers")
{
    private const string RE = "#e0261c", YE = "#ffd21c", DB = "#123a78", WH = "#fffaf0";

    private static readonly double[]
        Tel = [3, 7, 443, 7, 405, 233, 3, 235], Auto = [397, 255, 945, 253, 925, 429, 371, 441],
        Susto = [3, 465, 351, 461, 321, 767, 3, 767], Golpe = [371, 463, 919, 455, 887, 767, 335, 767];

    private static readonly Burst
        Paf = new(Star(13, 74, 118, 3), RE, YE, RE, 62, 300, 230),
        Zas = new(Star(12, 74, 116, 8), YE, RE, YE, 62, 300, 230),
        Boom = new(Star(15, 92, 136, 5), RE, WH, YE, 66, 350, 270),
        Kaboom = new(Star(14, 190, 300, 11), RE, YE, RE, 150, 760, 580);

    public override void Draw(Lienzo c, double w, double h, double t)
    {
        double u = Load.Cpu, amp = .8 + u * .32, e = t % 28 - 20, tr = Math.Sin(t * 40);
        double Beat(double o) { double q = (t * .5 + o) % 3; return q < .5 ? Math.Sin(q / .5 * Math.PI) * .16 : 0; }

        EnPagina(c);
        bool ring = t % 3 < 1.3;
        if (ring) Mover(c, Tel, tr * 3, Math.Sin(t * 31) * 2, 1.02, 200, 130);
        Mover(c, Auto, Math.Sin(t * 17) * 1.6, Math.Sin(t * 23) * 1.4, 1.025, 660, 350);
        if (u > .6) Mover(c, Susto, tr * 2 * u, Math.Sin(t * 33) * 2 * u, 1.03, 170, 600);
        double g = t % 4 / 4, hit = g < .1 ? Sm(g / .1) : g < .5 ? 1 : 1 - Sm((g - .5) / .5);
        Mover(c, Golpe, 0, 0, 1.005 + hit * .06, 560, 640);

        if (ring) Grito(c, L.T("¡RIIING!"), 316, 34, 44 * amp, RE, -.05 + tr * .02);
        Explotar(c, 1158, 92, (.72 + Beat(0)) * amp, -.05, Boom, L.T("¡BOOM!"));
        Explotar(c, 1172, 338, (.8 + Beat(1)) * amp, .06, Zas, L.T("¡ZAS!"));
        Grito(c, L.T("¡ZUUUM!"), 852, 402, 40 * amp, YE, -.12);
        if (g > .07 && g < .6) Explotar(c, 846, 506, (g < .14 ? (g - .07) / .07 : 1 + .03 * tr) * .56 * amp, .1, Paf, L.T("¡PAF!"));
        if (t % 5 < 3.4 || u > .8) Grito(c, u > .8 ? L.T("¡SOCORRO!") : L.T("¡AAAH!"), 176, 736, 40 * amp * (1 + .05 * tr * u), YE, -.06);

        // lo que piensa el detective
        var (a, b) = ((int)(t / 9) % 4) switch
        {
            0 => (L.T("¿Y si limpio"), L.T("los temporales?")),
            1 => (L.T("Mmm… ¿quién usa"), L.T("tanta memoria?")),
            2 => (L.T("¿Habrá una"), L.T("versión nueva?")),
            _ => (L.T("Un reinicio"), L.T("cada tanto…")),
        };
        Renglon(c, a, a, "Bangers", 25, 176, 818, 69, Ink);
        Renglon(c, b, b, "Bangers", 25, 176, 818, 99, Ink);
        Datos(c, t);
        c.restore();

        if (e > 0 && e < 5)
        {
            double z = e < .35 ? Sm(e / .35) * 1.12 : e < .5 ? 1.12 - (e - .35) * .8 : e > 4.3 ? 1 - Sm((e - 4.3) / .7) : 1 + .012 * tr;
            Explotar(c, w * .62, h * .7, z * S, -.07 + .02 * Math.Sin(t * 3), Kaboom, L.T("¡KABOOM!"));
        }
    }

    /// <summary>El globo de la morocha: el uso y la temperatura reales, escritos letra por letra.</summary>
    private void Datos(Lienzo c, double t)
    {
        double u = Load.Cpu, j = t % 12;
        int pct = Entero(u * 100), big = 1;
        string[] lines;
        bool alarm = u > .85;
        if (j >= 6 && Load.CpuTempC is { } temp)   // sin sensor no hay turno de temperatura
        {
            alarm = Load.Temp > .8;
            lines = [L.T("Temperatura:"), $"{Entero(temp)} °C", alarm ? L.T("¡Uf, qué calor!") : Load.Temp > .5 ? L.T("Tibia…") : L.T("¡Fresquita!")];
        }
        else if (alarm) lines = [L.T("¡Está al"), L.F("{0} %!", pct), L.T("¡No afloja!")];
        else { big = 2; lines = u > .55 ? [L.T("¡Qué ritmo!"), L.T("Va al"), L.F("{0} %…", pct)] : [L.T("Tranquila:"), L.T("apenas usa"), L.F("el {0} %", pct)]; }
        Globo(c, lines, j % 6, big, 22, 138, 1278, 502, Ink, alarm ? RE : DB);
    }
}
