using System.Windows.Media;
using Specs.Core;
using static Specs.Controls.Boceto;

namespace Specs.Controls;

/// <summary>Sala de Máquinas: caños de cobre, engranajes de bronce, vapor y relojes que marcan los datos de la PC.
/// Acá, el armado, la capa fija y lo que se mueve; caños, engranajes, chapas y relojes, en SteampunkScene.Piezas.cs.</summary>
internal sealed partial class SteampunkScene : ILoadScene
{
    // metales: sombra, medio oscuro, medio, luz, brillo
    private static readonly string[] BR = ["#2e1a08", "#6e4614", "#b0792a", "#e2b355", "#fff0b4"], CO = ["#2a0f08", "#6b2a14", "#b0522a", "#e08a52", "#ffd9b0"],
        FE = ["#0c0b0c", "#23211f", "#403c37", "#6b655c", "#aaa294"], BZ = ["#1e1208", "#4a3014", "#7a5426", "#a87c40", "#dcb878"];

    private const double DialA = 2.36, DialB = 7.07;

    private sealed record Gear(double X, double Y, double R, int N, string[] M, int Kind, double V, double Ph, int Id, Degradado Light);
    private sealed record Dial(string Kind, double X, double Y, double R);
    private sealed record Piston(double X, double Y, double Phase, Degradado Rod, Degradado Block);
    private sealed record Puff(int Source, double P0, double Dx, double R, double V);
    private sealed record Spark(double Dx, double Vy, double P);
    private sealed record Valve(double X, double Y, double R, string[] M, string Key);

    private double W, H, S;
    private readonly List<Gear> _gears = new();
    private readonly List<Dial> _dials = new();
    private Piston[] _pistons = [];
    private (double X, double Y, double R)[] _bulbs = [];
    private Valve[] _valves = [];
    private Puff[] _puffs = [];
    private Spark[] _sparks = [];
    private readonly Calcos _calcos = new();
    private SceneLoad _load = SceneLoad.Empty;

    public void SetLoad(in SceneLoad load) => _load = load;

    public void Resize(double w, double h)
    {
        W = w; H = h; S = h / 768;
        _calcos.Clear();
        var q = new Rng(8);

        // relojes sobre la consola
        bool wide = W - 250 * S > 900 * S;
        (string, double, double, double)[] list = wide
            ? [("ram", .285, .855, 60), ("cpu", .415, .815, 90), ("temp", .548, .85, 66), ("hora", .675, .82, 82), ("gpu", .797, .855, 60)]
            : [("cpu", .52, .82, 84), ("temp", .78, .85, 60)];
        _dials.Clear();
        foreach (var (k, gx, gy, r) in list) _dials.Add(new Dial(k, gx * W, gy * H, r * S));

        // trenes de engranajes: cada uno engrana con el anterior
        _gears.Clear();
        string[][] m = [BR, CO, BZ, FE];
        void Train(double gx, double gy, double v, params (double R, int N, double A, int M, int Kind)[] items)
        {
            double px = gx, py = gy, pr = 0, ps = v, pa = 0;
            int pn = 0;
            for (int i = 0; i < items.Length; i++)
            {
                var (r0, n, a, mi, kind) = items[i];
                double r = r0 * S, x = px, y = py, sp = v, ph = 0;
                if (i != 0)
                {
                    double d = Math.Min(r * .16, 13 * S), dist = pr + r - Math.Min(d, 13 * S) * .92;
                    x = px + Math.Cos(a) * dist; y = py + Math.Sin(a) * dist;
                    sp = -ps * pn / n;
                    ph = a + Math.PI + Math.PI / n + (double)pn / n * (a - pa);
                }
                _gears.Add(new Gear(x, y, r, n, m[mi], kind, sp, ph, _gears.Count, SheenFill(0, 0, r * .93)));
                px = x; py = y; pr = r; pn = n; ps = sp; pa = ph;
            }
        }
        Train(W * .955, H * .93, .22, (150, 34, 0, 0, 0), (72, 16, -2.35, 1, 1), (104, 23, -1.35, 2, 0), (54, 12, -2.6, 0, 2), (88, 20, -1.75, 3, 1));
        Train(W * .3, H * .28, -.3, (118, 26, 0, 0, 0), (58, 13, .55, 1, 2), (92, 20, -.35, 2, 1), (46, 10, .9, 0, 1), (70, 15, -.2, 3, 2));
        Train(W * .2, H * .97, .34, (92, 20, 0, 2, 0), (48, 11, -.9, 0, 1));
        Train(W * .5, H * 1.0, -.26, (78, 17, 0, 1, 1), (60, 13, -.25, 3, 2), (84, 19, .15, 2, 0));
        Train(W * .74, H * .12, .28, (96, 21, 0, 1, 1), (62, 14, .7, 0, 2), (80, 18, -.4, 2, 0));

        _pistons = new Piston[2];
        for (int i = 0; i < _pistons.Length; i++)
        {
            double x = (i == 0 ? .905 : .935) * W;
            _pistons[i] = new Piston(x, .3 * H, i * Math.PI, Cyl(x - 5 * S, 0, x + 5 * S, 0, FE), Cyl(x - 15 * S, 0, x + 15 * S, 0, BR));
        }
        _bulbs = [(.47 * W, .1 * H, 17 * S), (.62 * W, .06 * H, 17 * S), (.878 * W, .2 * H, 17 * S)];
        _valves = [new Valve(.86 * W, .665 * H, 34 * S, CO, "v0"), new Valve(.232 * W, .64 * H, 30 * S, CO, "v1")];
        _puffs = new Puff[42];
        for (int i = 0; i < _puffs.Length; i++) _puffs[i] = new Puff(i % 3, q.Next(), q.Next(-1, 1), q.Next(16, 34), q.Next(.16, .26));
        _sparks = new Spark[40];
        for (int i = 0; i < _sparks.Length; i++) _sparks[i] = new Spark(q.Next(-1, 1), q.Next(.4, 1), q.Next());
    }

    // ---------- capa fija ----------

    public void Still(Lienzo c, double w, double h)
    {
        var q = new Rng(23);
        var g = c.createLinearGradient(0, 0, 0, h);
        g.addColorStop(0, "#1b110b"); g.addColorStop(.6, "#241710"); g.addColorStop(1, "#120b07");
        c.fillStyle = g; c.fillRect(0, 0, w, h);

        // pared de chapas
        for (double y = -20 * S; y < h;)
        {
            double ph = q.Next(90, 170) * S;
            for (double x = q.Next(-90, 0) * S; x < w;)
            {
                double pw = q.Next(110, 240) * S;
                Plate(c, x, y, pw - 3 * S, ph - 3 * S, q.Next() < .28 ? BZ : FE);
                x += pw;
            }
            y += ph;
        }
        c.fillStyle = "rgba(14,7,3,.5)"; c.fillRect(0, 0, w, h);

        // maquinaria del fondo, en penumbra
        string[][] metals = [BZ, CO, FE];
        for (int i = 0; i < 26; i++)
        {
            double x = q.Next(0, w), y = q.Next(0, h), r = q.Next(24, 70) * S;
            c.save(); c.translate(x, y); c.rotate(q.Next(0, 1));
            PaintGear(c, r, (int)Math.Floor(r / S / 4.6 + .5) + 4, metals[i % 3], i % 3);
            c.restore();
            Sheen(c, x, y, r * .9);
        }
        for (int i = 0; i < 9; i++)
        {
            bool v = i % 2 != 0;
            double a = q.Next(0, 1), r = q.Next(6, 13) * S;
            if (v) Pipe(c, a * w, -5, a * w, h, r, i % 3 != 0 ? CO : BZ, q.Next(.1, .4), q.Next(.6, .9));
            else Pipe(c, -5, a * h, w, a * h, r, i % 3 != 0 ? BZ : CO, q.Next(.2, .4), q.Next(.6, .9));
        }
        c.fillStyle = "rgba(20,9,3,.52)"; c.fillRect(0, 0, w, h);

        // caños grandes
        void P(double x0, double y0, double x1, double y1, double r, string[] m, params double[] k) => Pipe(c, x0 * w, y0 * h, x1 * w, y1 * h, r * S, m, k);
        P(.2, .055, .8, .055, 21, CO, .25, .5, .75); P(-.01, .42, .355, .42, 15, BR, .62, .85); P(.395, .5, .395, .7, 15, BR, .3);
        Elbow(c, .395 * w - 40 * S, .42 * h + 40 * S, 40 * S, 15 * S, -TAU / 4, BR);
        P(.395, .42 + 40 / 768.0, .395, .52, 15, BR); P(.355, .42, .395 - 40 / w * S, .42, 15, BR);
        P(.6, .39, .84, .39, 24, CO, .2, .7); Elbow(c, .6 * w, .39 * h + 58 * S, 58 * S, 24 * S, TAU / 2, CO);
        P(.6 - 58 * S / w, .39 + 58 / 768.0, .6 - 58 * S / w, .74, 24, CO, .45); P(.84, .39, 1.02, .39, 24, CO, .4);
        P(.985, -.01, .985, .72, 26, CO, .16, .46, .8); P(.862, .44, .862, .74, 13, BR, .2, .85); P(.232, .45, .232, .8, 13, BR, .35, .8); P(.725, .43, .725, .7, 11, BZ, .4);

        // tubo de vidrio
        double tx = .955 * w;
        Rect(c, tx - 15 * S, .5 * h, 30 * S, .19 * h, "rgba(10,20,18,.75)");
        Flange(c, tx, .5 * h, 15 * S, true, BR); Flange(c, tx, .69 * h, 15 * S, true, BR);

        // consola
        Plate(c, .245 * w, .8 * h, .62 * w, .24 * h, BZ); Plate(c, .262 * w, .985 * h, .59 * w, .05 * h, BR);
        for (int i = 0; i < 5; i++)
        {
            double x = (.27 + i * .13) * w;
            c.strokeStyle = BR[3]; c.lineWidth = 1.6 * S; c.beginPath(); c.moveTo(x, .815 * h);
            c.bezierCurveTo(x + 30 * S, .805 * h, x + 26 * S, .84 * h, x + 8 * S, .832 * h);
            c.bezierCurveTo(x - 6 * S, .826 * h, x + 6 * S, .812 * h, x + 14 * S, .822 * h);
            c.stroke();
        }
        foreach (var v in _dials) Pipe(c, v.X, v.Y - v.R * 1.1, v.X, v.Y - v.R - 46 * S, 8 * S, CO, .5);

        // guías de los pistones y alambres de las lámparas
        foreach (var p in _pistons)
        {
            Plate(c, p.X - 17 * S, p.Y - 88 * S, 34 * S, 70 * S, BZ);
            Rect(c, p.X - 12 * S, p.Y - 22 * S, 24 * S, 14 * S, Cyl(p.X - 12 * S, 0, p.X + 12 * S, 0, BR));
        }
        foreach (var (x, y, r) in _bulbs) Line(c, [x, .055 * h, x, y - r * 2.2], "#0c0806", 3 * S);

        var shade = c.createRadialGradient(w * .58, h * .68, h * .2, w * .58, h * .6, w * .72);
        shade.addColorStop(0, "rgba(255,150,50,.10)"); shade.addColorStop(.45, "rgba(0,0,0,0)"); shade.addColorStop(1, "rgba(6,2,0,.72)");
        c.fillStyle = shade; c.fillRect(0, 0, w, h);
    }

    // ---------- lo que se mueve ----------

    private static readonly Color Fire = Color.FromRgb(255, 120, 40), Liquid = Color.FromRgb(90, 255, 170), Lamp = Color.FromRgb(255, 176, 84), Steam = Color.FromRgb(240, 228, 208);
    private static readonly string[] Flames = ["#d8431a", "#f79a2c", "#ffe89a"];

    // cada 36 segundos se libera presión durante 7: los mecanismos adelantan
    private static double Rush(double t)
    {
        double v = t % 36 - 22;
        return Math.Floor(t / 36) * 9 + (v < 0 ? 0 : v < 7 ? Sm(v / 7) * 9 : 9);
    }

    public void Draw(Lienzo c, double w, double h, double t)
    {
        double e = t % 36 - 22, go = e > 0 && e < 7 ? Sm(Math.Min(e, 7 - e) / .8) : 0, u = _load.Cpu, hot = _load.Temp, t2 = t + Rush(t);

        // caldera y brillo del fuego detrás de los engranajes
        double fx = .905 * w, fy = .56 * h;
        Glow(c, fx, fy, (120 + 60 * hot) * S, Fire, .28 + .3 * hot + .05 * Math.Sin(t * 9));

        foreach (var o in _gears)
        {
            Oval(c, o.X + 7 * S, o.Y + 10 * S, o.R * .96, o.R * .96, "rgba(0,0,0,.42)");
            c.save(); c.translate(o.X, o.Y); c.rotate(o.Ph + t2 * o.V);
            double side = o.R * 2 + 4;
            _calcos.Draw(c, "g" + o.Id, side, side, side / 2, side / 2, 1, x => PaintGear(x, o.R, o.N, o.M, o.Kind));
            c.restore();
            // La luz queda fija encima del disco que gira: un degradado guardado por engranaje (sin placa de video
            // cuesta bastante menos que copiar una imagen del mismo tamaño).
            c.save(); c.translate(o.X, o.Y); Oval(c, 0, 0, o.R * .93, o.R * .93, o.Light); c.restore();
        }

        foreach (var p in _pistons)
        {
            double d = (Math.Sin(t2 * 1.9 + p.Phase) * .5 + .5) * 60 * S;
            // el degradado es horizontal: el vástago y el émbolo cambian de alto o bajan sin rehacerlo
            Rect(c, p.X - 5 * S, p.Y - 12 * S, 10 * S, 34 * S + d, p.Rod);
            Rect(c, p.X - 15 * S, p.Y + 20 * S + d, 30 * S, 20 * S, p.Block);
            Hub(c, p.X, p.Y + 30 * S + d, 5 * S);
        }

        PuertaCaldera(c, t, fx, fy, hot, go);

        foreach (var v in _valves)
        {
            c.save(); c.translate(v.X, v.Y); c.rotate(Math.Sin(t * .4 + v.X) * .5 + (go != 0 ? e * 2 : 0));
            double side = v.R * 2.4;
            _calcos.Draw(c, v.Key, side, side, side / 2, side / 2, 1, q => Wheel(q, v.R, v.M));
            c.restore();
        }

        Tubo(c, t, w, h);

        for (int i = 0; i < _bulbs.Length; i++)
        {
            var (x, y, r) = _bulbs[i];
            double v = (.8 + .1 * Math.Sin(t * 23 + i * 4) * Math.Sin(t * 3 + i)) * (go != 0 && (int)Math.Floor(t * 12 + i) % 3 == 0 ? .4 : 1);
            Glow(c, x, y, r * 6.5, Lamp, .5 * v);
            c.save(); c.translate(x, y); _calcos.Draw(c, "b", r * 4, r * 5, r * 2, r * 2.5, 1, q => Bulb(q, 0, 0, r)); c.restore();
            c.strokeStyle = Lienzo.Rgba(255, Math.Floor(200 * v + .5), 110); c.lineWidth = 2 * S; c.beginPath();
            for (int k = 0; k < 6; k++) c.lineTo(x + (k % 2 != 0 ? 1 : -1) * r * .28, y - r * .5 + k * r * .2);
            c.stroke();
        }

        Relojes(c, t, go);

        // vapor: más con el uso
        ReadOnlySpan<double> src = [.862, .43, -.2, .232, .44, .1, .985, .73, -.5];
        int n = (int)Math.Floor(10 + u * 26 + go * 6 + .5);
        for (int i = 0; i < Math.Min(n, _puffs.Length); i++)
        {
            var p = _puffs[i];
            double z = (t * p.V * 1.6 + p.P0) % 1, sx = src[p.Source * 3], sy = src[p.Source * 3 + 1], dr = src[p.Source * 3 + 2],
                a = (1 - z) * Math.Min(1, z * 7) * (.2 + go * .16);
            if (a < .01) continue;
            double x = sx * w + (p.Dx * 34 + dr * 90) * z * S + Math.Sin(z * 6 + i) * 8 * S, y = sy * h - z * 190 * S * (1 + go * .5);
            Glow(c, x, y, (p.R * .5 + z * p.R * 1.9) * S, Steam, a);
        }

        if (go > .05)
        {
            var big = _gears[1];
            var dial = _dials[1];
            for (int i = 0; i < _sparks.Length; i++)
            {
                var s = _sparks[i];
                double z = (t * 1.7 + s.P) % 1, sx = i % 2 != 0 ? big.X : dial.X + dial.R * 1.5, sy = i % 2 != 0 ? big.Y - big.R : dial.Y - dial.R;
                double x = sx + s.Dx * 120 * z * S, y = sy - (s.Vy * 170 * z - 210 * z * z) * S;
                c.globalAlpha = (1 - z) * go;
                Line(c, [x, y, x - s.Dx * 9 * S, y + (s.Vy * 10 - 20 * z) * S], i % 3 != 0 ? "#ffd27a" : "#fff6d8", 2 * S);
                c.globalAlpha = 1;
            }
        }
    }

    private void PuertaCaldera(Lienzo c, double t, double fx, double fy, double hot, double go)
    {
        double r = 50 * S, side = r * 2.7;
        c.save(); c.translate(fx, fy);
        _calcos.Draw(c, "cald", side, side, side / 2, side / 2, 1, x => MarcoCaldera(x, r));
        c.beginPath(); c.arc(0, 0, r, 0, TAU); c.clip();
        for (int k = 0; k < 3; k++)
        {
            c.beginPath(); c.moveTo(-r, r);
            double z = (.9 + hot * .9 + go * .4) * (1 - k * .27);
            for (int i = 0; i <= 10; i++)
            {
                double x = -r + i / 10.0 * 2 * r, v = Math.Abs(Math.Sin(i * 1.7 + t * (5 + k) + k * 2)) * .5 + .5;
                c.lineTo(x, r - r * z * v * (1 - Math.Pow(Math.Abs(i - 5) / 6.0, 2)));
            }
            c.lineTo(r, r); c.closePath(); c.fillStyle = Flames[k]; c.fill();
        }
        for (int i = -2; i <= 2; i++) Rect(c, i * r * .4 - 2.5 * S, -r, 5 * S, r * 2, "#1a0f0a");
        c.restore();
    }

    /// <summary>Tubo de vidrio con líquido: la memoria en uso. Sin el dato, queda vacío.</summary>
    private void Tubo(Lienzo c, double t, double w, double h)
    {
        double x = .955 * w, y0 = .515 * h, y1 = .675 * h;
        if (_load.Ram is { } ram)
        {
            double y = Lerp(y1, y0, Clamp(ram, 0, 1));
            Rect(c, x - 11 * S, y, 22 * S, y1 - y, "#3fae7c"); Rect(c, x - 11 * S, y, 22 * S, 3 * S, "#b8ffd8");
            Glow(c, x, (y + y1) / 2, 60 * S, Liquid, .3);
            for (int i = 0; i < 7; i++)
            {
                double k = (t * (.3 + i * .05) + i * .37) % 1;
                Oval(c, x + Math.Sin(i * 3 + t * 2) * 6 * S, Lerp(y1, y, k), (1.5 + i % 3) * S, (1.5 + i % 3) * S, "rgba(220,255,235,.7)");
            }
        }
        Rect(c, x - 9 * S, y0 - 8 * S, 4 * S, y1 - y0 + 16 * S, "rgba(255,255,255,.28)");
    }

    private static string Nombre(string kind) => kind switch
    {
        "cpu" => L.T("PROCESADOR"),
        "temp" => L.T("GRADOS"),
        "ram" => L.T("MEMORIA"),
        "gpu" => L.T("GRÁFICOS"),
        _ => "",
    };

    private void Relojes(Lienzo c, double t, double go)
    {
        var now = DateTime.Now;
        foreach (var g in _dials)
        {
            string name = Nombre(g.Kind);
            Fijo(c, "d" + g.Kind + name, g.X, g.Y, g.R * 1.35, q => PaintDial(q, g.R, g.Kind, name));
            double jit = Math.Sin(t * 17) * .006 + Math.Sin(t * 7.3) * .006;
            if (g.Kind == "hora")
            {
                double m = now.Minute + now.Second / 60.0, hh = now.Hour % 12 + m / 60;
                Needle(c, g.X, g.Y, g.R * .68, hh / 12 * TAU - TAU / 4, "#1c120c", 4.2 * S);
                Needle(c, g.X, g.Y, g.R, m / 60 * TAU - TAU / 4, "#1c120c", 3 * S);
                Needle(c, g.X, g.Y, g.R * 1.05, now.Second / 60.0 * TAU - TAU / 4, "#b5271c", 1.3 * S);
            }
            else
            {
                double? data = g.Kind switch
                {
                    "cpu" => _load.Cpu,
                    "temp" => (_load.CpuTempC - 20) / 100,
                    "ram" => _load.Ram,
                    _ => _load.Gpu,
                };
                // sin el dato, la aguja queda en reposo
                double a = data is { } d ? Lerp(DialA, DialB, Clamp(d + jit + go * .02 * Math.Sin(t * 40), 0, 1)) : DialA;
                Needle(c, g.X, g.Y, g.R, a, "#8c1d14", 4 * S);
                string value = data is not { } v ? L.T("n/d")
                    : g.Kind == "temp" ? (int)Math.Floor(20 + v * 100 + .5) + "°" : (int)Math.Floor(v * 100 + .5) + "%";
                c.font = Fuente(g.R * .27); c.textAlign = "center"; c.textBaseline = "middle"; c.fillStyle = "#2a1a10";
                c.fillText(value, g.X, g.Y + g.R * .66);
            }
            Fijo(c, "x" + g.Kind, g.X, g.Y, g.R, q => Glass(q, 0, 0, g.R));
        }
    }

    /// <summary>Calco que no gira ni se estira, con centro en (x, y) y <paramref name="half"/> de medio lado: se copia
    /// punto por punto, alineado a los píxeles de la pantalla.</summary>
    private void Fijo(Lienzo c, string key, double x, double y, double half, Action<Lienzo> paint)
    {
        double m = Math.Ceiling(half) + 1;
        c.save(); c.translate(Math.Floor(x * c.Dpi + .5) / c.Dpi, Math.Floor(y * c.Dpi + .5) / c.Dpi);
        _calcos.Draw(c, key, m * 2, m * 2, m, m, 1, paint, false);
        c.restore();
    }

    /// <summary>Remache suelto de lo que se mueve: guardado como imagen, para no crear el degradado en cada cuadro.</summary>
    private void Hub(Lienzo c, double x, double y, double r)
    {
        double side = r * 3.2;
        c.save(); c.translate(x, y);
        _calcos.Draw(c, FormattableString.Invariant($"r{r}"), side, side, side / 2, side / 2, 1.5, q => Rivet(q, 0, 0, r, BR));
        c.restore();
    }
}
