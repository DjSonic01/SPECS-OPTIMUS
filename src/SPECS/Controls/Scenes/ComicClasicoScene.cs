using Specs.Core;
using static Specs.Controls.Boceto;

namespace Specs.Controls;

/// <summary>Cómic Clásico: una historieta de aventuras de los años 40 y 50, impresa en papel de diario que ya se puso amarillo.
/// Los puntos son de una página de 1680 × 944.</summary>
internal sealed class ComicClasicoScene : HistorietaScene
{
    private const string Red = "#c8321f", Yellow = "#f7c843", Cream = "#f3e3bd", Blue = "#1f4a5c";

    private static readonly double[]
        Tren = Box(16, 16, 555, 313), Ciudad = Box(1125, 17, 1664, 313), Radio = Box(16, 329, 555, 606), Avion = Box(573, 330, 1106, 606),
        Sereno = Box(16, 625, 555, 924), Golpe = Box(573, 625, 1106, 924), Vacia = Box(1125, 330, 1664, 606);

    private static readonly Burst Pum = new(Star(13, 74, 116, 21), Red, Yellow, Red, 62, 300, 230);

    public ComicClasicoScene() : base("comic-clasico.png", 1680, 944, "Ranchers", "Comic Neue") => Ink = "#17120e";

    private static double[] Box(double x0, double y0, double x1, double y1) => [x0, y0, x1, y0, x1, y1, x0, y1];

    public override void Draw(Lienzo c, double w, double h, double t)
    {
        double u = Load.Cpu, amp = .85 + u * .3, tr = Math.Sin(t * 38);
        EnPagina(c);

        // el tren tiembla sobre las vías y el farol late
        double rail = Math.Abs(Math.Sin(t * (5 + 4 * .6)));
        Mover(c, Tren, Math.Sin(t * 13) * 1.2, rail * 2.4, 1.018, 300, 240);
        c.save(); Recortar(c, Tren);
        Glow(c, 309, 76, 150, Lienzo.Rgba(255, 236, 160), .42 + .14 * Math.Sin(t * 7));
        c.restore();
        if (t % 9 < 3) Grito(c, L.T("¡CHU-CHÚ!"), 400, 276, 48 * amp, Yellow, -.06 + tr * .012);

        // reflectores que barren el cielo
        c.save(); Recortar(c, Ciudad);
        Haz(c, 1302, 246, -.82 + .34 * Math.Sin(t * .42), .17);
        Haz(c, 1463, 240, -2.28 + .32 * Math.Sin(t * .36 + 1.7), .17);
        c.restore();

        // ondas de la radio
        c.save(); Recortar(c, Radio);
        for (int i = 0; i < 3; i++)
        {
            double k = (t * .45 + i / 3.0) % 1;
            c.globalAlpha = (1 - k) * .75; c.strokeStyle = Yellow; c.lineWidth = 7 * (1 - k) + 1;
            c.beginPath(); c.arc(286, 466, 120 + k * 210, 0, Math.Tau); c.stroke();
        }
        c.restore();
        if ((t + 4) % 9 < 3.4) Grito(c, L.T("¡ATENCIÓN!"), 286, 580, 46 * amp, Cream, tr * .008);

        // el biplano
        double dive = Math.Sin(t * .9);
        Mover(c, Avion, dive * 9 + Math.Sin(t * 21) * .8, dive * 7, 1.06, 830, 470);
        if ((t + 2) % 7 < 3) Grito(c, L.T("¡RRRUUUM!"), 700, 562, 44 * amp, Red, -.1 + tr * .01);

        // el sereno: con mucho uso, tiembla
        if (u > .55) Mover(c, Sereno, tr * 2.4 * u, Math.Sin(t * 31) * 2 * u, 1.02, 290, 780);
        c.save(); Recortar(c, Sereno);
        Glow(c, 424, 848, 170, Lienzo.Rgba(255, 214, 110), .3 + .12 * Math.Sin(t * 9) * Math.Sin(t * 3.7));
        c.restore();
        if (u > .8 || (t + 6) % 11 < 3) Grito(c, u > .8 ? L.T("¡SOCORRO!") : L.T("¡GLUP!"), 452, 656, 42 * amp, Yellow, .06);

        // el piloto pega
        double g = t % 5 / 5, hit = g < .09 ? Sm(g / .09) : g < .45 ? 1 : 1 - Sm((g - .45) / .55);
        Mover(c, Golpe, 0, 0, 1.005 + hit * .07, 700, 790);
        if (g > .06 && g < .55) Explotar(c, 1010, 850, (g < .12 ? (g - .06) / .06 : 1 + .03 * tr) * .62 * amp, .08, Pum, L.T("¡PUM!"));

        Cartel(c, t, amp, tr);
        Piloto(c, t);
        Periodista(c, t);
        c.restore();

        double e = t % 36 - 26;
        if (e > 0 && e < 8) Diario(c, w * .6, h * .54, e);
    }

    private static void Haz(Lienzo c, double x, double y, double angle, double spread)
    {
        double a = angle - spread / 2, b = angle + spread / 2;
        Poly(c, [x, y, x + Math.Cos(a) * 420, y + Math.Sin(a) * 420, x + Math.Cos(b) * 420, y + Math.Sin(b) * 420], Lienzo.Rgba(255, 240, 160, .26));
    }

    /// <summary>La viñeta vacía: estallidos, y entre uno y otro los datos que haya.</summary>
    private void Cartel(Lienzo c, double t, double amp, double tr)
    {
        double j = t % 7;
        if (j < 2.6)
        {
            string shout = ((int)(t / 7) % 4) switch { 0 => L.T("¡BANG!"), 1 => L.T("¡CRASH!"), 2 => L.T("¡PUM!"), _ => L.T("¡ZAS!") };
            double z = j < .22 ? Sm(j / .22) * 1.1 : j < .34 ? 1.1 - (j - .22) * .8 : j > 2.3 ? 1 - Sm((j - 2.3) / .3) : 1;
            Grito(c, shout, 1395, 466, 128 * z * Math.Min(1.05, amp), Red, -.08 + tr * .01);
            return;
        }
        var facts = new List<(string Name, double Value)>();
        if (Load.Ram is { } ram) facts.Add((L.T("Memoria"), ram));
        if (Load.Gpu is { } gpu) facts.Add((L.T("Gráficos"), gpu));
        if (Load.Disk is { } disk) facts.Add((L.T("Disco"), disk));
        if (facts.Count == 0) facts.Add((L.T("Procesador"), Load.Cpu));
        var (name, value) = facts[(int)(t / 7) % facts.Count];
        double k = Math.Min(1, (j - 2.6) / .25);
        c.save(); c.globalAlpha = k;
        Renglon(c, name.ToUpper(L.Culture), name.ToUpper(L.Culture), "Ranchers", 46, 300, 1395, 420, Ink);
        Renglon(c, L.F("{0} %", Entero(value * 100)), L.F("{0} %", Entero(value * 100)), "Ranchers", 104, 320, 1395, 506, Red);
        c.restore();
    }

    private void Piloto(Lienzo c, double t)
    {
        string[] lines = ((int)(t / 10) % 4) switch
        {
            0 => [L.T("¡Basura a la vista!"), L.T("Hay que limpiar"), L.T("los temporales.")],
            1 => [L.T("Sin copia"), L.T("de seguridad"), L.T("yo no despego.")],
            2 => [L.T("Rumbo fijo:"), L.T("controladores"), L.T("al día.")],
            _ => [L.T("¿Tantos programas"), L.T("al arrancar?"), L.T("¡Peso de más!")],
        };
        Globo(c, lines.Select(x => x.ToUpper(L.Culture)).ToArray(), t % 10, -1, 21, 172, 992, 107, Ink, Ink);
    }

    /// <summary>La periodista llama a la redacción con el uso y la temperatura reales.</summary>
    private void Periodista(Lienzo c, double t)
    {
        double j = t % 12, u = Load.Cpu;
        bool heat = j >= 6 && Load.CpuTempC is not null, alarm = heat ? Load.Temp > .8 : u > .85;
        string top = heat ? alarm ? L.T("¡Esto hierve!") : L.T("Temperatura:") : alarm ? L.T("¡Paren las rotativas!") : u > .55 ? L.T("¡Hay movimiento!") : L.T("Todo en calma:");
        string data = heat ? $"{Entero(Load.CpuTempC!.Value)} °C" : L.F("{0} %", Entero(u * 100));
        Globo(c, [top.ToUpper(L.Culture), data], j % 6, 1, 20, 186, 1538, 672, Ink, alarm ? Red : Blue);
    }

    /// <summary>¡Extra, extra! Un diario que entra girando, con el titular del momento.</summary>
    private void Diario(Lienzo c, double x, double y, double e)
    {
        double k = e < 1.3 ? Sm(e / 1.3) : e > 7.3 ? 1 - Sm((e - 7.3) / .7) : 1;
        if (k <= .02) return;
        bool hot = Load.Temp > .8 && Load.CpuTempC is not null, busy = Load.Cpu > .85;
        string head = hot ? L.T("¡Ola de calor!") : busy ? L.T("¡Procesador al límite!") : Load.Cpu > .55 ? L.T("¡Jornada agitada!") : L.T("¡Reina la calma!");
        string sub = hot ? L.F("El procesador llega a {0} °C", Entero(Load.CpuTempC!.Value)) : L.F("El procesador trabaja al {0} %", Entero(Load.Cpu * 100));

        c.save(); c.translate(x, y); c.rotate((1 - k) * -14 - .05); c.scale(k * S * .92, k * S * .92);
        c.fillStyle = Lienzo.Rgba(20, 14, 8, .45); c.fillRect(-292, -352, 604, 724);
        Rect(c, -302, -362, 604, 724, "#efe2c2");
        c.strokeStyle = Ink; c.lineWidth = 3; c.strokeRect(-302, -362, 604, 724);
        Renglon(c, L.T("La Gaceta de tu PC"), L.T("La Gaceta de tu PC"), "IM Fell English SC", 62, 550, 0, -308, Ink);
        Line(c, [-274, -266, 274, -266], Ink, 4); Line(c, [-274, -259, 274, -259], Ink, 1.4);
        string date = DateTime.Now.ToString("D", L.Culture);
        Renglon(c, date, date, "IM Fell English SC", 21, 540, 0, -243, Ink);
        Line(c, [-274, -226, 274, -226], Ink, 1.4);
        Renglon(c, head.ToUpper(L.Culture), head.ToUpper(L.Culture), "Ranchers", 92, 540, 0, -164, Ink);
        Renglon(c, sub, sub, "Ranchers", 38, 540, 0, -94, Red);
        Recorte(c, 640, 352, 440, -274, -58, 330, 196);
        c.strokeStyle = Ink; c.lineWidth = 2.5; c.strokeRect(-274, -58, 330, 196);
        c.beginPath();   // columnas de texto
        for (int i = 0; i < 13; i++) { double yy = -50 + i * 15; c.moveTo(76, yy); c.lineTo(i % 6 == 5 ? 190 : 274, yy); }
        for (int col = 0; col < 3; col++)
            for (int i = 0; i < 12; i++) { double xx = -274 + col * 188, yy = 164 + i * 15; c.moveTo(xx, yy); c.lineTo(xx + (i % 5 == 4 ? 110 : 172), yy); }
        c.strokeStyle = Lienzo.Rgba(40, 32, 24, .55); c.lineWidth = 4; c.stroke();
        c.restore();
    }
}
