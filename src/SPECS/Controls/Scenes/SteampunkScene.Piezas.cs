using static Specs.Controls.Boceto;

namespace Specs.Controls;

/// <summary>Las piezas: caños, codos, bridas, remaches, engranajes, volantes, chapas, relojes y lámparas.</summary>
internal sealed partial class SteampunkScene
{
    private static string Fuente(double size) => FormattableString.Invariant($"{size}px Rye");

    private static readonly double[] CylAt = [0, .1, .26, .36, .46, .66, .88, 1];
    private static readonly int[] CylTone = [0, 1, 3, 4, 3, 2, 1, 0];

    private static Degradado Cyl(double x0, double y0, double x1, double y1, string[] m)
    {
        var g = new Degradado(x0, y0, x1, y1);
        for (int i = 0; i < CylAt.Length; i++) g.addColorStop(CylAt[i], m[CylTone[i]]);
        return g;
    }

    private static Degradado Stops(Degradado g, ReadOnlySpan<(double At, string Color)> stops)
    {
        foreach (var (at, color) in stops) g.addColorStop(at, color);
        return g;
    }

    private void Rivet(Lienzo c, double x, double y, double r, string[] m)
    {
        Oval(c, x + r * .25, y + r * .35, r * 1.15, r * 1.15, "rgba(0,0,0,.55)");
        var g = Stops(c.createRadialGradient(x - r * .35, y - r * .4, 0, x, y, r), [(0, m[4]), (.35, m[3]), (.75, m[2]), (1, m[0])]);
        Oval(c, x, y, r, r, g);
    }

    private void Pipe(Lienzo c, double x0, double y0, double x1, double y1, double r, string[] m, params double[] seams)
    {
        bool v = Math.Abs(y1 - y0) > Math.Abs(x1 - x0);
        double x = v ? x0 - r : Math.Min(x0, x1), y = v ? Math.Min(y0, y1) : y0 - r, pw = v ? r * 2 : Math.Abs(x1 - x0), ph = v ? Math.Abs(y1 - y0) : r * 2;
        Rect(c, x + 6 * S, y + 8 * S, pw, ph, "rgba(0,0,0,.42)");
        c.fillStyle = v ? Cyl(x0 - r, 0, x0 + r, 0, m) : Cyl(0, y0 - r, 0, y0 + r, m);
        c.fillRect(x, y, pw, ph);
        foreach (double k in seams) Flange(c, Lerp(x0, x1, k), Lerp(y0, y1, k), r, v, m);
    }

    private void Flange(Lienzo c, double x, double y, double r, bool v, string[] m)
    {
        double a = r * 1.32, b = 9 * S;
        void Ring(double o, double d)
        {
            c.fillStyle = v ? Cyl(x - a, 0, x + a, 0, m) : Cyl(0, y - a, 0, y + a, m);
            if (v) c.fillRect(x - a, y + o, a * 2, d); else c.fillRect(x + o, y - a, d, a * 2);
        }
        if (v) Rect(c, x - a + 5 * S, y - b + 6 * S, a * 2, b * 2 + 2 * S, "rgba(0,0,0,.4)");
        else Rect(c, x - b + 5 * S, y - a + 6 * S, b * 2, a * 2, "rgba(0,0,0,.4)");
        Ring(-b, b - 1 * S); Ring(1 * S, b - 1 * S);
        for (int i = -1; i <= 1; i++)
            for (int j = 0; j < 2; j++)
            {
                double o = j == 0 ? -b / 2 : b / 2 + .5 * S;
                Rivet(c, v ? x + i * a * .66 : x + o, v ? y + o : y + i * a * .66, 2.6 * S, m);
            }
    }

    // codo: arco con el degradado del caño
    private void Elbow(Lienzo c, double x, double y, double radius, double r, double a0, string[] m)
    {
        var g = Stops(c.createRadialGradient(x, y, radius - r, x, y, radius + r),
            [(0, m[0]), (.12, m[1]), (.3, m[2]), (.5, m[3]), (.62, m[4]), (.72, m[3]), (.9, m[1]), (1, m[0])]);
        c.beginPath(); c.arc(x + 6 * S, y + 8 * S, radius, a0, a0 + TAU / 4);
        c.strokeStyle = "rgba(0,0,0,.42)"; c.lineWidth = r * 2; c.lineCap = "butt"; c.stroke();
        c.beginPath(); c.arc(x, y, radius, a0, a0 + TAU / 4); c.strokeStyle = g; c.stroke();
        for (int i = 0; i < 2; i++)
        {
            double a = a0 + i * TAU / 4;
            Flange(c, x + Math.Cos(a) * radius, y + Math.Sin(a) * radius, r, Math.Abs(Math.Cos(a)) > .5, m);
        }
    }

    private static void GearPath(Lienzo c, double r, int n, double d)
    {
        c.beginPath();
        ReadOnlySpan<double> off = [-.27, -.16, .16, .27];
        for (int i = 0; i < n; i++)
        {
            double a = i / (double)n * TAU, s = TAU / n;
            for (int k = 0; k < 4; k++)
            {
                double q = k is 0 or 3 ? r - d : r, x = Math.Cos(a + off[k] * s) * q, y = Math.Sin(a + off[k] * s) * q;
                if (i == 0 && off[k] < -.2) c.moveTo(x, y); else c.lineTo(x, y);
            }
        }
        c.closePath();
    }

    /// <summary>Engranaje centrado en 0,0.</summary>
    private void PaintGear(Lienzo c, double r, int n, string[] m, int kind)
    {
        double d = Math.Min(r * .16, 13 * S);
        void Ring(double radius, ReadOnlySpan<(double At, string Color)> stops)
            => Oval(c, 0, 0, radius, radius, Stops(c.createRadialGradient(0, 0, 0, 0, 0, radius), stops));

        GearPath(c, r, n, d);
        c.fillStyle = Stops(c.createRadialGradient(0, 0, r * .6, 0, 0, r), [(0, m[2]), (.62, m[2]), (.8, m[3]), (1, m[1])]);
        c.fill(); c.strokeStyle = m[0]; c.lineWidth = 1.6 * S; c.stroke();
        Ring(r - d * 1.35, [(0, m[2]), (.86, m[2]), (.93, m[3]), (.96, m[4]), (1, m[1])]);
        Ring(r - d * 2.1, [(0, m[1]), (.94, m[1]), (1, m[0])]);
        double ri = r - d * 2.4;
        if (kind == 0)
        {
            Oval(c, 0, 0, ri, ri, "#0c0806");
            for (int i = 0; i < 6; i++)
            {
                c.save(); c.rotate(i / 6.0 * TAU);
                Poly(c, [0, -r * .13, ri + 2, -r * .075, ri + 2, r * .075, 0, r * .13], Cyl(0, -r * .1, 0, r * .1, m));
                c.restore();
            }
        }
        else if (kind == 1)
        {
            Ring(ri, [(0, m[3]), (.5, m[2]), (1, m[1])]);
            for (int i = 0; i < 5; i++)
            {
                double a = i / 5.0 * TAU;
                Oval(c, Math.Cos(a) * ri * .62, Math.Sin(a) * ri * .62, ri * .24, ri * .24, m[0]);
                Oval(c, Math.Cos(a) * ri * .62 + 1.5 * S, Math.Sin(a) * ri * .62 + 2 * S, ri * .21, ri * .21, "#0c0806");
            }
        }
        else
        {
            Ring(ri, [(0, m[2]), (.6, m[1]), (.9, m[2]), (1, m[0])]);
            for (int i = 0; i < 8; i++)
            {
                double a = i / 8.0 * TAU;
                Rivet(c, Math.Cos(a) * ri * .72, Math.Sin(a) * ri * .72, Math.Max(2 * S, r * .045), m);
            }
        }
        Ring(r * .27, [(0, m[2]), (.7, m[3]), (.86, m[4]), (1, m[0])]);
        Ring(r * .17, [(0, m[3]), (.7, m[1]), (1, m[0])]);
        Rivet(c, 0, 0, r * .1, m);
        Rect(c, -r * .02, -r * .16, r * .04, r * .07, m[0]);
    }

    // luz fija sobre un disco que gira: arriba a la izquierda claro, abajo a la derecha oscuro
    private static Degradado SheenFill(double x, double y, double r) => Stops(new Degradado(x - r * .7, y - r * .7, x + r * .7, y + r * .7),
        [(0, "rgba(255,238,190,.34)"), (.38, "rgba(255,238,190,0)"), (.6, "rgba(0,0,0,0)"), (1, "rgba(0,0,0,.5)")]);

    private static void Sheen(Lienzo c, double x, double y, double r) => Oval(c, x, y, r, r, SheenFill(x, y, r));

    private void Wheel(Lienzo c, double r, string[] m)
    {
        c.lineCap = "butt";
        var g = Stops(c.createRadialGradient(0, 0, r * .72, 0, 0, r), [(0, m[0]), (.2, m[2]), (.5, m[4]), (.7, m[3]), (1, m[0])]);
        for (int i = 0; i < 5; i++)
        {
            c.save(); c.rotate(i / 5.0 * TAU);
            Rect(c, 0, -r * .07, r * .85, r * .14, Cyl(0, -r * .07, 0, r * .07, m));
            c.restore();
        }
        c.beginPath(); c.arc(0, 0, r * .86, 0, TAU); c.strokeStyle = g; c.lineWidth = r * .26; c.stroke();
        Rivet(c, 0, 0, r * .2, BR);
    }

    private void Plate(Lienzo c, double x, double y, double w, double h, string[] m)
    {
        Rect(c, x + 5 * S, y + 6 * S, w, h, "rgba(0,0,0,.45)");
        var g = Stops(c.createLinearGradient(x, y, x + w, y + h), [(0, m[2]), (.3, m[1]), (.55, m[2]), (1, m[0])]);
        Rect(c, x, y, w, h, g);
        c.strokeStyle = m[3]; c.lineWidth = 1.4 * S; c.beginPath(); c.moveTo(x, y + h); c.lineTo(x, y); c.lineTo(x + w, y); c.stroke();
        c.strokeStyle = m[0]; c.beginPath(); c.moveTo(x + w, y); c.lineTo(x + w, y + h); c.lineTo(x, y + h); c.stroke();
        int n = Math.Max(1, (int)Math.Floor(w / (46 * S) + .5)), k = Math.Max(1, (int)Math.Floor(h / (46 * S) + .5));
        for (int i = 0; i <= n; i++)
            for (int j = 0; j < 2; j++)
                Rivet(c, Lerp(x + 9 * S, x + w - 9 * S, i / (double)n), j == 0 ? y + 9 * S : y + h - 9 * S, 3 * S, m);
        for (int i = 1; i < k; i++)
            for (int j = 0; j < 2; j++)
                Rivet(c, j == 0 ? x + 9 * S : x + w - 9 * S, Lerp(y + 9 * S, y + h - 9 * S, i / (double)k), 3 * S, m);
    }

    private static readonly string[] Roman = ["XII", "I", "II", "III", "IIII", "V", "VI", "VII", "VIII", "IX", "X", "XI"];

    /// <summary>Carcasa y esfera de un reloj, centradas en 0,0.</summary>
    private void PaintDial(Lienzo c, double r, string kind, string name)
    {
        const string ink = "#2a1a10";
        Oval(c, 7 * S, 10 * S, r * 1.2, r * 1.2, "rgba(0,0,0,.5)");
        var g = Stops(c.createLinearGradient(-r, -r, r, r), [(0, BR[4]), (.2, BR[3]), (.45, BR[1]), (.62, BR[2]), (.8, BR[3]), (1, BR[0])]);
        Oval(c, 0, 0, r * 1.2, r * 1.2, g);
        Oval(c, 0, 0, r * 1.07, r * 1.07, BR[0]);
        var g2 = Stops(c.createLinearGradient(r, r, -r, -r), [(0, BR[3]), (.5, BR[1]), (1, BR[0])]);
        Oval(c, 0, 0, r * 1.045, r * 1.045, g2);
        for (int i = 0; i < 8; i++)
        {
            double a = (i + .5) / 8 * TAU;
            Rivet(c, Math.Cos(a) * r * 1.135, Math.Sin(a) * r * 1.135, r * .045, BR);
        }
        var f = Stops(c.createRadialGradient(-r * .15, -r * .2, 0, 0, 0, r), [(0, "#fff3d0"), (.62, "#f0dcaa"), (.9, "#c9a668"), (1, "#7a5a30")]);
        Oval(c, 0, 0, r, r, f);
        c.strokeStyle = ink; c.lineCap = "butt";
        c.textAlign = "center"; c.textBaseline = "middle";
        if (kind == "hora")
        {
            c.font = Fuente(r * .2); c.fillStyle = ink;
            for (int i = 0; i < 60; i++)
            {
                double a = i / 60.0 * TAU, k = i % 5 != 0 ? .95 : .92;
                Line(c, [Math.Cos(a) * r * .88, Math.Sin(a) * r * .88, Math.Cos(a) * r * k, Math.Sin(a) * r * k], ink, (i % 5 != 0 ? 1 : 2.4) * S);
            }
            for (int i = 0; i < Roman.Length; i++)
            {
                double a = i / 12.0 * TAU - TAU / 4;
                c.fillText(Roman[i], Math.Cos(a) * r * .72, Math.Sin(a) * r * .72);
            }
            return;
        }
        c.beginPath(); c.arc(0, 0, r * .8, Lerp(DialA, DialB, .8), DialB); c.strokeStyle = "#b5271c"; c.lineWidth = r * .1; c.stroke();
        c.beginPath(); c.arc(0, 0, r * .8, Lerp(DialA, DialB, .6), Lerp(DialA, DialB, .8)); c.strokeStyle = "#d08a1c"; c.stroke();
        c.beginPath(); c.arc(0, 0, r * .86, DialA, DialB); c.strokeStyle = ink; c.lineWidth = 1.4 * S; c.stroke();

        double lo = kind == "temp" ? 20 : 0, hi = kind == "temp" ? 120 : 100;
        c.font = Fuente(r * .155); c.fillStyle = ink;
        for (int i = 0; i <= 50; i++)
        {
            double a = Lerp(DialA, DialB, i / 50.0), k = i % 10 == 0 ? .72 : i % 5 == 0 ? .77 : .81;
            Line(c, [Math.Cos(a) * r * .86, Math.Sin(a) * r * .86, Math.Cos(a) * r * k, Math.Sin(a) * r * k], ink, (i % 10 != 0 ? 1 : 2.2) * S);
            if (i % 10 == 0)
                c.fillText(FormattableString.Invariant($"{Math.Floor(Lerp(lo, hi, i / 50.0) + .5)}"), Math.Cos(a) * r * .57, Math.Sin(a) * r * .57);
        }
        // el nombre se achica si en otro idioma no entra
        double size = r * .125, max = r * .96;
        c.font = Fuente(size);
        double width = c.measureText(name);
        if (width > max) c.font = Fuente(size * max / width);
        c.fillText(name, 0, -r * .3);
    }

    private void Needle(Lienzo c, double x, double y, double r, double a, string f, double w)
    {
        c.save(); c.translate(x + 3 * S, y + 4 * S); c.rotate(a); Poly(c, [-r * .2, -w, r * .8, 0, -r * .2, w], "rgba(0,0,0,.3)"); c.restore();
        c.save(); c.translate(x, y); c.rotate(a); Poly(c, [-r * .22, -w * 1.3, r * .8, 0, -r * .22, w * 1.3], f); c.restore();
        Hub(c, x, y, r * .1);
    }

    private static void Glass(Lienzo c, double x, double y, double r)
    {
        c.save(); c.beginPath(); c.arc(x, y, r, 0, TAU); c.clip();
        var g = Stops(c.createLinearGradient(x - r, y - r, x + r * .4, y + r * .5),
            [(0, "rgba(255,255,255,.5)"), (.42, "rgba(255,255,255,.12)"), (.43, "rgba(255,255,255,0)"), (1, "rgba(255,255,255,0)")]);
        Oval(c, x - r * .25, y - r * .55, r * 1.1, r * .8, g, -.5);
        c.restore();
    }

    private void MarcoCaldera(Lienzo c, double r)
    {
        Oval(c, 5 * S, 8 * S, r * 1.24, r * 1.24, "rgba(0,0,0,.5)");
        var g = Stops(c.createLinearGradient(-r, -r, r, r), [(0, FE[3]), (.4, FE[1]), (.7, FE[2]), (1, FE[0])]);
        Oval(c, 0, 0, r * 1.24, r * 1.24, g);
        for (int i = 0; i < 10; i++)
        {
            double a = i / 10.0 * TAU;
            Rivet(c, Math.Cos(a) * r * 1.11, Math.Sin(a) * r * 1.11, 4 * S, BR);
        }
        Oval(c, 0, 0, r, r, "#140603");
    }

    private void Bulb(Lienzo c, double x, double y, double r)
    {
        Rect(c, x - r * .5, y - r * 2.2, r, r * 1.1, Cyl(x - r * .5, 0, x + r * .5, 0, BR));
        for (int i = 0; i < 3; i++) Line(c, [x - r * .55, y - r * (2 - i * .3), x + r * .55, y - r * (1.9 - i * .3)], BR[0], 1.4 * S);
        var g = Stops(c.createRadialGradient(x - r * .3, y - r * .4, 0, x, y, r * 1.1),
            [(0, "rgba(255,244,214,.5)"), (.7, "rgba(180,120,60,.25)"), (1, "rgba(255,220,160,.5)")]);
        Oval(c, x, y, r, r * 1.18, g);
    }
}
