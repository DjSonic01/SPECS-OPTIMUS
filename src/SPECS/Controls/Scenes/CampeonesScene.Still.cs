using System.Windows.Media;

namespace Specs.Controls;

// Capa fija (se pinta una vez por tamaño) y las formas que no cambian entre cuadros.
internal sealed partial class CampeonesScene
{
    private readonly Trazado _contorno = new(), _fuera = new(), _vallaBase = new(), _vallaCel = new(), _vallaClara = new();
    private readonly Trazado[] _conos = [new(), new(), new(), new(), new(), new()];
    private readonly Degradado?[] _haz = new Degradado?[6];

    private void ArmarFijos(double W)
    {
        _contorno.Clear();
        Contorno(_contorno, W);
        // todo lo de afuera: la pantalla en un sentido y el contorno en el otro (queda hueco)
        _fuera.Clear();
        _fuera.moveTo(0, 0); _fuera.lineTo(0, 768); _fuera.lineTo(W, 768); _fuera.lineTo(W, 0); _fuera.closePath();
        Contorno(_fuera, W);

        // vallado
        _vallaBase.Clear(); _vallaCel.Clear(); _vallaClara.Clear();
        int n = 0;
        for (double x = 0; x < W; x += 70, n++)
        {
            double a = Piso(x, W), b = Piso(x + 70, W), ha = 11 * Escala(x, W), hb = 11 * Escala(Math.Min(W, x + 70), W);
            Poly(_vallaBase, [x, a - 3, x + 70, b - 3, x + 70, b + hb, x, a + ha]);
            Poly(n % 2 == 1 ? _vallaCel : _vallaClara, [x + 3, a, x + 67, b, x + 67, b + hb - 4, x + 3, a + ha - 4]);
        }

        // conos del reflector
        _redHit = double.NaN;
        double x0 = W * .73, y0 = Rim(x0, W) - 34, x1 = _bx, y1 = BY + 14;
        // en el boceto son seis conos encimados; acá cada uno es un anillo (con el siguiente calado) que ya trae la
        // luz acumulada: se ve igual y cada píxel se pinta una sola vez
        ReadOnlySpan<double> anchos = [96, 80, 65, 51, 38, 26];
        for (int i = 0; i < 6; i++)
        {
            var g = new Degradado(x0, y0, x1, y1);
            g.addColorStop(0, Haz(.13, i)); g.addColorStop(.7, Haz(.06, i)); g.addColorStop(1, Haz(.035, i));
            _haz[i] = g;
            var t = _conos[i];
            t.Clear();
            double a = anchos[i];
            t.moveTo(x0 - 6, y0); t.lineTo(x0 + 6, y0); t.lineTo(x1 + a, y1);
            t.ellipse(x1, y1, a, a * .24, 0, 0, Math.PI); t.closePath();
            if (i == 5) continue;
            a = anchos[i + 1];
            t.moveTo(x0 - 6, y0); t.lineTo(x1 - a, y1);
            t.ellipse(x1, y1, a, a * .24, 0, Math.PI, 0, true); t.lineTo(x0 + 6, y0); t.closePath();
        }
    }

    /// <summary>Color de la luz donde se enciman <paramref name="i"/> + 1 conos.</summary>
    private static System.Windows.Media.Color Haz(double a, int i) => Lienzo.Rgba(225, 242, 255, 1 - Math.Pow(1 - a, i + 1));

    /// <summary>Contorno exacto del estadio (techo, costados y base), para apagar solo eso.</summary>
    private static void Contorno(Trazado c, double W)
    {
        double xa = W * .105, xb = W * .912;
        for (int i = 0; i <= 40; i++)
        {
            double x = Lerp(xa - 12, xb + 12, i / 40.0);
            if (i > 0) c.lineTo(x, Techo(x, W) - 9); else c.moveTo(x, Techo(x, W) - 9);
        }
        c.lineTo(xb + 16, Rim(xb, W) + 4);
        c.quadraticCurveTo(xb + 6, 460, xb + W * .028, Piso(xb, W));
        for (int i = 40; i >= 0; i--) { double x = Lerp(xa - W * .028, xb + W * .028, i / 40.0); c.lineTo(x, Piso(x, W) + 1); }
        c.quadraticCurveTo(xa - 6, 460, xa - 16, Rim(xa, W) + 4);
        c.closePath();
    }

    private void Vallado(Lienzo c, bool vivo)
    {
        c.fillStyle = "#081830"; c.fill(_vallaBase);
        c.fillStyle = vivo ? "#69b6de" : CEL; c.fill(_vallaCel);
        c.fillStyle = "#c9dfee"; c.fill(_vallaClara);
    }

    private static void Glow(Lienzo c, double x, double y, double r, int red, int green, int blue, double a)
    {
        var g = c.createRadialGradient(x, y, 0, x, y, r);
        g.addColorStop(0, Lienzo.Rgba(red, green, blue, a)); g.addColorStop(.4, Lienzo.Rgba(red, green, blue, a * .35));
        g.addColorStop(1, Lienzo.Rgba(red, green, blue, 0));
        c.fillStyle = g; c.fillRect(x - r, y - r, r * 2, r * 2);
    }

    private static Degradado VGrad(Lienzo c, double y0, double y1, params string[] stops)
    {
        var g = c.createLinearGradient(0, y0, 0, y1);
        for (int i = 0; i < stops.Length; i++) g.addColorStop(i / (stops.Length - 1.0), stops[i]);
        return g;
    }

    public void Still(Lienzo c, double w, double h)
    {
        double W = _w;
        var g2 = Rnd(2022);
        c.save(); c.scale(_s, _s);
        Cielo(c, W, g2);
        Horizonte(c, W, g2);
        Cancha(c, W, g2);
        Estadio(c, W, g2);
        Cartel(c, W);
        Techado(c, W);
        Vallado(c, false);
        Focos(c, W);
        c.restore();
    }

    private void Cielo(Lienzo c, double W, Func<double> g2)
    {
        c.fillStyle = VGrad(c, 0, 470, "#030a18", "#061226", "#0c2854", "#1d4a84", "#3d6390");
        c.fillRect(0, 0, W, 470);
        for (int i = 0; i < 260; i++)
        {
            double y = g2() * 320;
            c.globalAlpha = (.25 + g2() * .6) * (1 - y / 380);
            double x = g2() * W, rx = g2() < .06 ? 1.6 : .8, ry = g2() < .06 ? 1.6 : .8;
            Ell(c, x, y, rx, ry, "#eaf6ff");
        }
        c.globalAlpha = 1;
        Glow(c, W * .53, 300, 560, 40, 110, 220, .30);
    }

    // dunas lejanas y torres inventadas a los lados
    private void Horizonte(Lienzo c, double W, Func<double> g2)
    {
        void Duna(double y, double amp, double ph, string col)
        {
            c.fillStyle = col; c.beginPath(); c.moveTo(0, 580);
            for (double x = 0; x <= W + 12; x += 12)
                c.lineTo(x, y + Math.Sin(x * .011 + ph) * amp + Math.Sin(x * .027 + ph * 2) * amp * .35);
            c.lineTo(W, 580); c.fill();
        }
        void Torre(double x, double @base, double alto, double an, int tipo)
        {
            double top = @base - alto;
            Glow(c, x, top + 8, 34, 255, 214, 140, .35);
            if (tipo == 0)          // aguja facetada
            {
                Poly(c, [x - an, @base, x - an * .25, top, x, top - 22, x + an * .25, top, x + an, @base], "#10223f");
                Poly(c, [x, top - 22, x + an * .25, top, x + an, @base, x + an * .2, @base], "#1b3459");
            }
            else if (tipo == 1)     // vela curva
            {
                c.fillStyle = "#142a4b"; c.beginPath(); c.moveTo(x - an, @base);
                c.quadraticCurveTo(x - an * .8, top + alto * .25, x + an * .5, top);
                c.lineTo(x + an * .6, @base); c.fill();
                c.strokeStyle = "rgba(255,214,140,.7)"; c.lineWidth = 1.2; c.beginPath(); c.moveTo(x - an, @base);
                c.quadraticCurveTo(x - an * .8, top + alto * .25, x + an * .5, top); c.stroke();
            }
            else                    // fuste con mirador
            {
                c.fillStyle = "#132745"; c.fillRect(x - an * .35, top, an * .7, alto);
                Ell(c, x, top + 14, an * 1.1, 6, "#1d385e");
                c.fillStyle = "rgba(255,224,160,.9)"; c.fillRect(x - an, top + 13, an * 2, 1.6);
                c.fillRect(x - .6, top - 16, 1.2, 16);
            }
            for (double y = top + 24; y < @base - 6; y += 8)
                for (int k = -1; k <= 1; k++)
                    if (g2() < .42) { c.fillStyle = g2() < .7 ? "#ffd58a" : "#bfe4ff"; c.fillRect(x + k * an * .24 - .8, y, 1.7, 2.6); }
            Ell(c, x, top - (tipo == 0 ? 22 : tipo == 2 ? 16 : 0), 2, 2, "#ffb0a0");
        }

        Duna(420, 16, 1.2, "#24395c");
        Torre(W * .018, 432, 118, 9, 2); Torre(W * .046, 432, 160, 12, 0); Torre(W * .078, 432, 96, 13, 1); Torre(W * .112, 432, 130, 8, 2);
        Torre(W * .928, 436, 58, 9, 1); Torre(W * .95, 436, 68, 8, 0); Torre(W * .988, 436, 52, 8, 2);
        Duna(452, 13, 3.9, "#2b3350");
        Duna(492, 11, 5.6, "#1c2440");
        c.fillStyle = VGrad(c, 420, 470, "rgba(150,170,210,0)", "rgba(150,170,210,.18)", "rgba(150,170,210,0)");
        c.fillRect(0, 420, W, 50);
    }

    private void Cancha(Lienzo c, double W, Func<double> g2)
    {
        // césped
        c.fillStyle = VGrad(c, 526, 768, "#1d6b45", "#23905a", "#1C7A45", "#0f4f30");
        c.fillRect(0, 526, W, 242);
        double y = 532, d = 8;
        for (int i = 0; y < 768; y += d, d *= 1.27, i++)
            if (i % 2 == 1) { c.fillStyle = "rgba(190,255,190,.10)"; c.fillRect(0, y, W, d); }
        for (int i = 0; i < 2600; i++)
        {
            double yy = 532 + g2() * 236, k = (yy - 526) / 242;
            c.fillStyle = g2() < .5 ? "rgba(210,255,200,.13)" : "rgba(0,30,15,.18)";
            c.fillRect(g2() * W, yy, 1 + k, 1.5 + k * 3);
        }
        Glow(c, _gcx - 60, 660, 330, 220, 255, 225, .22);
        Glow(c, W * .3, 700, 320, 220, 255, 225, .12);

        // líneas del área: las perpendiculares a la línea de gol fugan a un mismo punto
        double vx = _gcx + 84 * W / 1366, vy = 430;
        double Px(double x, double y1) => vx + (x - vx) * (y1 - vy) / (640 - vy);
        c.strokeStyle = "rgba(240,250,255,.9)"; c.lineCap = "round";
        void Linea(double a, double b, double cc, double dd, double an) { c.lineWidth = an; c.beginPath(); c.moveTo(a, b); c.lineTo(cc, dd); c.stroke(); }
        Linea(0, 640, W, 640, 3.2);
        double l = _gcx - _ghw * 1.55, rr = _gcx + _ghw * 1.45;
        Linea(l, 640, Px(l, 664), 664, 3); Linea(rr, 640, Px(rr, 664), 664, 3); Linea(Px(l, 664), 664, Px(rr, 664), 664, 3.2);
        double al = _gcx - _ghw * 2.7, ar = _gcx + _ghw * 2.6;
        Linea(al, 640, Px(al, 732), 732, 4); Linea(ar, 640, Px(ar, 732), 732, 4); Linea(Px(al, 732), 732, Px(ar, 732), 732, 4.2);
        c.lineWidth = 4; c.beginPath(); c.ellipse(_bx - 8, 732, 96, 22, 0, .02, Math.PI - .02); c.stroke();
        Ell(c, _bx, BY + BR - 3, 12, 4, "#eef8ff");
    }

    /// <summary>Recorre el borde superior del cuenco.</summary>
    private static void Borde(Lienzo c, double W, double dy, double x0, double x1)
    {
        for (int i = 0; i <= 48; i++)
        {
            double x = Lerp(x0, x1, i / 48.0);
            if (i > 0) c.lineTo(x, Rim(x, W) + dy); else c.moveTo(x, Rim(x, W) + dy);
        }
    }

    private void Estadio(Lienzo c, double W, Func<double> g2)
    {
        // cáscara
        double xa = W * .105, xb = W * .912;
        c.fillStyle = VGrad(c, 310, 570, "#152a4a", "#091428");
        c.beginPath(); Borde(c, W, 0, xa, xb);
        c.quadraticCurveTo(xb + 4, 450, xb + W * .028, Piso(xb, W));
        for (int i = 40; i >= 0; i--) { double x = Lerp(xa - W * .028, xb + W * .028, i / 40.0); c.lineTo(x, Piso(x, W)); }
        c.quadraticCurveTo(xa - 4, 450, xa, Rim(xa, W)); c.fill();
        // fachada lateral con lamas de luz
        c.lineWidth = 2;
        for (int i = 0; i < 4; i++)
        {
            c.strokeStyle = Lienzo.Rgba(255, 205, 120, .5 - i * .09);
            for (int lado = 0; lado < 2; lado++)
            {
                double x = lado == 0 ? xa : xb; int d = lado == 0 ? -1 : 1;
                c.beginPath(); c.moveTo(x + d * i * 3, Rim(x, W) + 10 + i * 30);
                c.quadraticCurveTo(x + d * (10 + i * 5), 450 + i * 18, x + d * W * .024, Piso(x, W) - 4); c.stroke();
            }
        }

        // tribunas llenas
        string[] piel = ["#8a6656", "#a97e66", "#6e5148", "#bd9478"], ropa = [CEL, "#e8f2fb", CEL, "#e8f2fb", "#3b6f9e", "#1f3556", "#8fb6d4"];
        double x0 = xa + 8, x1 = xb - 8;
        void Fila(double k, double paso, double r, double luz)
        {
            for (double x = x0 + g2() * paso; x < x1;)
            {
                double e = Escala(x, W), y = Lerp(Rim(x, W) + 14, Piso(x, W) - 8, k) + (g2() - .5) * 2.2, rr = r * e;
                if (((x - W * .53) % 124 + 124) % 124 > 9)
                {
                    c.globalAlpha = luz * (.6 + g2() * .4);
                    c.fillStyle = ropa[(int)(g2() * ropa.Length)]; c.fillRect(x - rr * 1.25, y + rr * .5, rr * 2.5, rr * 1.9);
                    Ell(c, x, y, rr * .82, rr * .92, piel[(int)(g2() * 4)]);
                }
                x += paso * e * (.82 + g2() * .36);
            }
        }
        void Franja(double k0, double k1, Estilo col)
        {
            c.fillStyle = col; c.beginPath();
            for (int i = 0; i <= 48; i++)
            {
                double x = Lerp(x0, x1, i / 48.0), y = Lerp(Rim(x, W) + 14, Piso(x, W) - 8, k0);
                if (i > 0) c.lineTo(x, y); else c.moveTo(x, y);
            }
            for (int i = 48; i >= 0; i--) { double x = Lerp(x0, x1, i / 48.0); c.lineTo(x, Lerp(Rim(x, W) + 14, Piso(x, W) - 8, k1)); }
            c.closePath(); c.fill();
        }
        Franja(-.05, 1.05, "#0c1a33");
        for (int i = 0; i < 12; i++) { double k = i / 11.0; Fila(k * .48, 5.4 + k * 1.4, 1.7 + k * .6, .5 + k * .24); }
        Franja(.52, .63, "#0a1730");
        c.globalAlpha = .75; Franja(.545, .578, CEL); c.globalAlpha = 1;
        for (int i = 0; i < 7; i++) { double k = i / 6.0; Fila(.66 + k * .34, 7.6 + k * 1.6, 2.6 + k * .9, .64 + k * .24); }
        c.globalAlpha = 1;
        // escaleras que acompañan la curva
        for (double x = W * .53 - 124 * 8 + 4; x < x1; x += 124)
        {
            if (x < x0 + 6) continue;
            double d = (x - W * .53) * .07;
            Poly(c, [x - 2, Rim(x, W) + 14, x + 2, Rim(x, W) + 14, x + d + 6, Piso(x + d, W) - 4, x + d - 6, Piso(x + d, W) - 4], "rgba(150,175,215,.18)");
        }
        Franja(-.05, 1.05, VGrad(c, 320, 556, "rgba(4,10,26,.55)", "rgba(4,10,26,0)", "rgba(4,10,26,0)"));
    }

    // cartel con la fecha
    private static void Cartel(Lienzo c, double W)
    {
        double sx = W * .498;
        Glow(c, sx, 471, 170, 116, 199, 242, .35);
        c.fillStyle = "#8aa6c4"; c.fillRect(sx - 100, 440, 3, 20); c.fillRect(sx + 97, 440, 3, 20);
        c.fillStyle = "#c9a24a"; c.fillRect(sx - 118, 446, 236, 52);
        c.fillStyle = VGrad(c, 449, 495, "#0b2547", "#04101f"); c.fillRect(sx - 115, 449, 230, 46);
        c.font = "38px 'Bebas Neue', sans-serif"; c.textAlign = "center"; c.textBaseline = "middle";
        c.fillStyle = "rgba(255,210,90,.28)"; c.fillText("18·12·2022", sx + 1.5, 475);
        c.fillStyle = "#FFE39A"; c.fillText("18·12·2022", sx, 474);
    }

    // corona del techo: costillas curvas con luz dorada
    private static void Techado(Lienzo c, double W)
    {
        double xa = W * .105, xb = W * .912;
        c.fillStyle = VGrad(c, 270, 355, "rgba(255,214,130,.05)", "rgba(255,190,95,.42)");
        c.beginPath(); Borde(c, W, 2, xa - 14, xb + 14);
        for (int i = 48; i >= 0; i--) { double x = Lerp(xa + 6, xb - 6, i / 48.0); c.lineTo(x, Techo(x, W)); }
        c.fill();
        const int n = 34;
        for (int i = 0; i <= n; i++)
        {
            double x = Lerp(xa - 12, xb + 12, (double)i / n), lean = (W * .53 - x) * .05;
            for (int capa = 0; capa < 2; capa++)
            {
                c.strokeStyle = capa == 0 ? "rgba(255,195,90,.20)" : "#e9d3a2"; c.lineWidth = capa == 0 ? 7 : 2.4;
                c.beginPath(); c.moveTo(x, Rim(x, W) + 5);
                c.quadraticCurveTo(x - lean * .7 - (x < W * .53 ? 13 : -13), Rim(x, W) - 30, x + lean, Techo(x + lean, W) - 6); c.stroke();
            }
        }
        for (int capa = 0; capa < 2; capa++)
        {
            double an = capa == 0 ? 9 : 3;
            c.strokeStyle = capa == 0 ? "rgba(255,200,100,.28)" : "#fff0c4"; c.lineWidth = an; c.beginPath();
            for (int i = 0; i <= 48; i++)
            {
                double x = Lerp(xa + 4, xb - 4, i / 48.0);
                if (i > 0) c.lineTo(x, Techo(x, W)); else c.moveTo(x, Techo(x, W));
            }
            c.stroke();
            c.lineWidth = an * 1.6; c.beginPath(); Borde(c, W, 5, xa - 14, xb + 14); c.stroke();
        }
    }

    // focos, haces y neblina
    private static void Focos(Lienzo c, double W)
    {
        foreach (var fx in (ReadOnlySpan<double>)[.17, .33, .73, .875])
        {
            double x = W * fx, y = Rim(x, W) - 34, tx = W * (.55 + (fx - .55) * .35);
            var g = c.createLinearGradient(x, y, tx, 700);
            g.addColorStop(0, "rgba(225,242,255,.30)"); g.addColorStop(.6, "rgba(225,242,255,.07)"); g.addColorStop(1, "rgba(225,242,255,0)");
            Poly(c, [x - 8, y, x + 8, y, tx + 150, 700, tx - 110, 700], g);
            Glow(c, x, y, 70, 230, 244, 255, .75);
            for (int i = -2; i <= 2; i++) for (int j = 0; j < 2; j++) Ell(c, x + i * 7, y - 3 + j * 6, 2.6, 2.2, "#ffffff");
        }
        c.fillStyle = VGrad(c, 500, 610, "rgba(160,205,245,0)", "rgba(160,205,245,.16)", "rgba(160,205,245,0)");
        c.fillRect(0, 500, W, 110);
    }
}
