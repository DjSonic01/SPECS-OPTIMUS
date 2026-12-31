using System.Windows.Media;
using Specs.Core;
using static Specs.Controls.Boceto;

namespace Specs.Controls;

/// <summary>
/// Base de las skins de interior de PC: ventiladores que giran según el uso real de la placa de video y del procesador,
/// memorias que se encienden hasta la cantidad usada y pantallas con los datos. Trabaja en un gabinete de 1600 × 900.
/// </summary>
internal abstract class EquipoScene : ILoadScene
{
    protected const double W = 1600, H = 900;
    protected enum Air { Gpu, Case }
    protected sealed record Fan(double X, double Y, double R, int Blades, Air By, double Dir = 1);

    protected SceneLoad Load = SceneLoad.Empty;
    protected readonly Calcos Calcos = new();
    protected double K, Ox, Oy;
    protected Color Led;
    protected string LedHex = "", LedSoft = "";
    protected Fan[] Fans = [];

    private double[] _angle = [];
    private double _last = double.NaN, _gpuSpeed, _caseSpeed;
    /// <summary>Camino recorrido por el aire o el líquido, para que al cambiar la velocidad nada salte.</summary>
    protected double Flow;

    public void SetLoad(in SceneLoad load) => Load = load;

    public virtual void Resize(double w, double h)
    {
        Calcos.Clear();
        K = Math.Max(w / W, h / H);
        Ox = (w - W * K) * .6; Oy = (h - H * K) * .7;
        if (_angle.Length != Fans.Length) _angle = Fans.Select((_, i) => i * 1.3).ToArray();
    }

    public void Still(Lienzo c, double w, double h)
    {
        c.save(); c.translate(Ox, Oy); c.scale(K, K);
        Case(c);
        c.restore();
    }

    public void Draw(Lienzo c, double w, double h, double t)
    {
        double dt = double.IsNaN(_last) ? 0 : Math.Clamp(t - _last, 0, .25), boost = Boost(t);
        bool first = double.IsNaN(_last);
        _last = t;
        double gpu = 1.2 + 15 * (Load.Gpu ?? 0) + boost * 7, box = 1.2 + 10 * Load.Cpu + boost * 5;
        _gpuSpeed = first ? gpu : _gpuSpeed + (gpu - _gpuSpeed) * Math.Min(1, dt * .9);
        _caseSpeed = first ? box : _caseSpeed + (box - _caseSpeed) * Math.Min(1, dt * .9);
        Flow += dt * _caseSpeed / 6;
        for (int i = 0; i < Fans.Length; i++) _angle[i] = (_angle[i] + dt * Fans[i].Dir * (Fans[i].By == Air.Gpu ? _gpuSpeed : _caseSpeed)) % Math.Tau;

        c.save(); c.translate(Ox, Oy); c.scale(K, K);
        for (int i = 0; i < Fans.Length; i++) Spin(c, Fans[i], _angle[i], Fans[i].By == Air.Gpu ? _gpuSpeed : _caseSpeed);
        Live(c, t, boost);
        c.restore();
    }

    /// <summary>Impulso: cada tanto, unos segundos con las luces y los ventiladores a pleno.</summary>
    protected static double Boost(double t) { double e = t % 34 - 26; return e is > 0 and < 6 ? Sm(Math.Min(e, 6 - e) / 1.1) : 0; }

    /// <summary>Lo quieto: gabinete, placa madre, placa de video.</summary>
    protected abstract void Case(Lienzo c);
    /// <summary>Luces, líquido y datos.</summary>
    protected abstract void Live(Lienzo c, double t, double boost);

    // ---------- ventiladores ----------

    /// <summary>El hueco del ventilador, con su marco y los tornillos.</summary>
    protected void Well(Lienzo c, Fan f, string rim, bool screws = false)
    {
        Oval(c, f.X, f.Y, f.R * 1.07, f.R * 1.07, Vg(c, f.Y - f.R, f.Y + f.R, "#050607", rim));
        Oval(c, f.X, f.Y, f.R * 1.02, f.R * 1.02, "#050608");
        var deep = c.createRadialGradient(f.X, f.Y, f.R * .2, f.X, f.Y, f.R);
        deep.addColorStop(0, "#14181b"); deep.addColorStop(.75, "#0a0c0e"); deep.addColorStop(1, "#020303");
        Oval(c, f.X, f.Y, f.R * .99, f.R * .99, deep);
        if (!screws) return;
        for (int i = 0; i < 4; i++)
        {
            double a = Math.PI / 4 + i * Math.PI / 2, x = f.X + Math.Cos(a) * f.R * 1.32, y = f.Y + Math.Sin(a) * f.R * 1.32;
            Oval(c, x, y, 6, 6, "#3a4145"); Oval(c, x, y, 3, 3, "#0c0e10");
        }
    }

    private void Spin(Lienzo c, Fan f, double angle, double speed)
    {
        double side = f.R * 2.04, blur = Clamp((speed - 3) / 13, 0, 1);
        c.save(); c.translate(f.X, f.Y);
        c.save(); c.rotate(angle);
        Calcos.Draw(c, $"aspas{f.R}/{f.Blades}/{f.Dir}", side, side, side / 2, side / 2, K, x => Blades(x, f));
        c.restore();
        if (blur > 0)
        {
            // de más rápido, las aspas se funden en un disco
            int level = (int)(blur * 6 + .5);
            Calcos.Draw(c, $"disco{f.R}/{level}", side, side, side / 2, side / 2, K, x =>
            {
                var g = x.createRadialGradient(0, 0, f.R * .28, 0, 0, f.R * .96);
                g.addColorStop(0, Lienzo.Rgba(120, 132, 138, .05 * level)); g.addColorStop(.7, Lienzo.Rgba(74, 84, 90, .075 * level)); g.addColorStop(1, Lienzo.Rgba(20, 24, 27, .08 * level));
                Oval(x, 0, 0, f.R * .96, f.R * .96, g);
                x.lineWidth = 1.2;
                for (int i = 0; i < 6; i++) { x.strokeStyle = Lienzo.Rgba(210, 225, 230, .012 * level); x.beginPath(); x.arc(0, 0, f.R * (.4 + i * .09), 0, Math.Tau); x.stroke(); }
            });
        }
        Calcos.Draw(c, $"centro{f.R}", side, side, side / 2, side / 2, K, x => Hub(x, f));
        c.restore();
    }

    private static void Blades(Lienzo c, Fan f)
    {
        double r = f.R * .95, h = f.R * .27, step = Math.Tau / f.Blades;
        for (int i = 0; i < f.Blades; i++)
        {
            c.save(); c.rotate(i * step); if (f.Dir < 0) c.scale(1, -1);
            double w = step * .8;
            c.beginPath(); c.moveTo(h * .9, 0);
            c.quadraticCurveTo(r * .55, -r * .1, r * Math.Cos(w * .55), r * Math.Sin(w * .55) - r * .04);
            c.arc(0, 0, r, w * .55, w * 1.35);
            c.quadraticCurveTo(r * .52, r * .34, h * Math.Cos(w), h * Math.Sin(w));
            c.closePath();
            var g = c.createLinearGradient(r * .5, -r * .1, r * .5, r * .55);
            g.addColorStop(0, "#5b656b"); g.addColorStop(.28, "#333a3f"); g.addColorStop(1, "#14181b");
            c.fillStyle = g; c.fill();
            c.strokeStyle = Lienzo.Rgba(190, 205, 212, .3); c.lineWidth = 1.4;
            c.beginPath(); c.moveTo(h * .9, 0); c.quadraticCurveTo(r * .55, -r * .1, r * Math.Cos(w * .55), r * Math.Sin(w * .55) - r * .04); c.stroke();
            c.restore();
        }
    }

    private void Hub(Lienzo c, Fan f)
    {
        double h = f.R * .28;
        Oval(c, 0, 0, h * 1.08, h * 1.08, "#050607");
        var g = c.createLinearGradient(-h, -h, h, h);
        g.addColorStop(0, "#4a5359"); g.addColorStop(.5, "#1d2226"); g.addColorStop(1, "#0c0f11");
        Oval(c, 0, 0, h, h, g);
        c.strokeStyle = LedHex; c.lineWidth = f.R * .022; c.beginPath(); c.arc(0, 0, h * .68, 0, Math.Tau); c.stroke();
        Oval(c, 0, 0, h * .5, h * .5, "#15191c");
    }

    // ---------- piezas ----------

    /// <summary>Pistas, contactos y chips de una placa, siempre en el mismo lugar.</summary>
    protected static void Board(Lienzo c, double x0, double y0, double x1, double y1, uint seed, string trace, string via)
    {
        var r = new Rng(seed);
        c.save(); c.beginPath(); c.rect(x0, y0, x1 - x0, y1 - y0); c.clip();
        c.strokeStyle = trace; c.lineWidth = 1.5; c.lineJoin = "round";
        for (int i = 0; i < 46; i++)
        {
            double x = Math.Round(r.Next(x0, x1) / 12) * 12, y = Math.Round(r.Next(y0, y1) / 12) * 12, d = r.Next() < .5 ? 1 : -1;
            int lines = (int)r.Next(1, 6);
            double a = r.Next(30, 200), b = r.Next(20, 90), e = r.Next(40, 220);
            for (int k = 0; k < lines; k++) Trace(x, y + k * 6, a - k * 4, b, e, d);
        }
        c.fillStyle = via;
        for (int i = 0; i < 90; i++) { c.beginPath(); c.arc(r.Next(x0, x1), r.Next(y0, y1), r.Next(1.4, 2.8), 0, Math.Tau); c.fill(); }
        for (int i = 0; i < 22; i++)
        {
            double x = r.Next(x0, x1), y = r.Next(y0, y1), w = r.Next(12, 40), h = r.Next(8, 26);
            Rect(c, x, y, w, h, "#07090a"); c.fillStyle = Lienzo.Rgba(255, 255, 255, .07); c.fillRect(x, y, w, 2);
            c.fillStyle = Lienzo.Rgba(190, 200, 205, .25);
            for (double q = x + 2; q < x + w - 2; q += 5) { c.fillRect(q, y - 3, 2, 3); c.fillRect(q, y + h, 2, 3); }
        }
        c.restore();

        void Trace(double x, double y, double a, double b, double e, double d)
        {
            c.beginPath(); c.moveTo(x, y); c.lineTo(x + a, y); c.lineTo(x + a + b, y + b * d); c.lineTo(x + a + b + e, y + b * d); c.stroke();
        }
    }

    /// <summary>Disipador de aletas.</summary>
    protected static void Fins(Lienzo c, double x, double y, double w, double h, bool vertical, string light, string dark)
    {
        Rect(c, x, y, w, h, vertical ? Vg(c, y, y + h, light, dark) : Hg(c, x, x + w, light, dark));
        c.fillStyle = Lienzo.Rgba(0, 0, 0, .5);
        if (vertical) for (double q = x + 6; q < x + w - 3; q += 11) c.fillRect(q, y, 5, h);
        else for (double q = y + 6; q < y + h - 3; q += 11) c.fillRect(x, q, w, 5);
        c.fillStyle = Lienzo.Rgba(255, 255, 255, .14); c.fillRect(x, y, w, 2);
    }

    /// <summary>Módulos de memoria apagados.</summary>
    protected static void Sticks(Lienzo c, double x, double y, double w, double h, double gap, int n)
    {
        for (int i = 0; i < n; i++)
        {
            double q = x + i * gap;
            Rect(c, q - 5, y - 14, w + 10, 12, "#0a0c0d"); Rect(c, q - 5, y + h + 2, w + 10, 12, "#0a0c0d");
            Rect(c, q, y, w, h, Hg(c, q, q + w, "#3a4247", "#1a1f22", "#0d1012"));
            c.fillStyle = Lienzo.Rgba(255, 255, 255, .12); c.fillRect(q, y, 2, h);
            Rect(c, q + w * .3, y + 8, w * .4, h - 16, "#0a0d0e");
        }
    }

    /// <summary>La luz de cada módulo llega hasta la memoria usada; sin lectura, quedan apagados.</summary>
    protected void Lit(Lienzo c, double x, double y, double w, double h, double gap, int n, double t, double boost)
    {
        if (Load.Ram is not { } ram) return;
        double top = (h - 16) * Clamp(ram, .02, 1);
        for (int i = 0; i < n; i++)
        {
            double q = x + i * gap + w / 2, a = .8 + .2 * Math.Sin(t * 1.8 - i * .7);
            c.globalAlpha = Math.Min(1, a + boost * .2); Rect(c, q - w * .2, y + h - 8 - top, w * .4, top, LedHex); c.globalAlpha = 1;
            c.save(); c.translate(q, y + h - 8 - top / 2); c.scale(.16, 1); Glow(c, 0, 0, top * .56 + 20, Led, .3 * a); c.restore();
        }
    }

    protected static void Text(Lienzo c, string s, string font, double size, double x, double y, Estilo color, string align = "center", double max = double.MaxValue)
    {
        c.font = FormattableString.Invariant($"{size}px {font}");
        double width = c.measureText(s);
        if (width > max) c.font = FormattableString.Invariant($"{size * max / width}px {font}");
        c.textAlign = align; c.textBaseline = "middle"; c.fillStyle = color; c.fillText(s, x, y);
    }

    protected static string Pct(double? v) => v is { } x ? L.F("{0} %", (int)Math.Floor(x * 100 + .5)) : L.T("n/d");
    protected static string Deg(double? v) => v is { } x ? $"{(int)Math.Floor(x + .5)} °C" : L.T("n/d");

    /// <summary>Reflejo del vidrio templado.</summary>
    protected static void Glass(Lienzo c)
    {
        Poly(c, [180, 0, 420, 0, -40, 900, -280, 900], Lienzo.Rgba(255, 255, 255, .022));
        Poly(c, [1010, 0, 1330, 0, 870, 900, 550, 900], Lienzo.Rgba(255, 255, 255, .026));
        Poly(c, [1370, 0, 1420, 0, 960, 900, 910, 900], Lienzo.Rgba(255, 255, 255, .02));
    }
}
