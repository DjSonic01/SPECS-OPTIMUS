using System.Windows;
using System.Windows.Media;

namespace Specs.Controls;

/// <summary>
/// Noche de Campeones: estadio inventado visto desde el arco, con hinchada,
/// gol, festejo y tres estrellas. Ciclo de 42 s. Los jugadores son siluetas anónimas.
/// Acá: armado y capa móvil. La capa fija está en CampeonesScene.Still.cs y el equipo en CampeonesScene.Equipo.cs.
/// </summary>
internal sealed partial class CampeonesScene : ISkinScene
{
    private const double P = 42, TAU = Math.PI * 2;
    private const string CEL = "#74C7F2", ORO = "#FFD25A";

    private record struct Hincha(double X, double Dy, double Ph, double Sz, int Pose, int Col, int Piel, int Extra, bool Tapa);
    private record struct Bandera(double X, double Y, double W, double H, double Ph, bool Diez);
    private record struct Conf(bool Burst, int D, int Col, double Ph, double Spin, double Sway, double T0, double X, double Vx, double Vy);
    private record struct Fuego(double T0, double X, double Y, double R, int Col, double Ph);
    private record struct Humo(double X, double Ph, int Col, double D);
    private record struct Polvo(double K, double O, double Ph, double V);
    private record struct Titila(double X, double Y, double Ph, double F);

    private double _s = 1, _w = 1366;          // escala y ancho en unidades de diseño (alto 768)
    private double _gcx, _ghw, _bx;            // arco y pelota
    private const double GTop = 494, GBase = 640, BTop = 522, BBase = 606, BY = 690, BR = 17, BTr = 9.5;
    private double Tx => _gcx + _ghw * .74;
    private const double Ty = GTop + 20;

    private Hincha[] _front = [];
    private Bandera[] _flags = [];
    private Conf[] _conf = [];
    private Fuego[] _fw = [];
    private Humo[] _humo = [];
    private Polvo[] _polvo = [];
    private Titila[] _twk = [];

    /// <summary>El azar del original: <c>seed * 16807 % 2147483647</c>.</summary>
    private static Func<double> Rnd(long seed) => () => (seed = seed * 16807 % 2147483647) / 2147483647.0;

    private static double Clamp(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
    private static double Ease(double a, double b, double t) { var k = Clamp((t - a) / (b - a)); return k * k * (3 - 2 * k); }
    private static double Lerp(double a, double b, double k) => a + (b - a) * k;

    // cuenco del estadio: en el centro la tribuna está lejos y es baja; los extremos vienen hacia adelante y crecen
    private static double Uu(double x, double w) { var u = x / w - .53; return u * u; }
    private static double Rim(double x, double w) => 364 - 260 * Uu(x, w);
    private static double Piso(double x, double w) => 530 + 200 * Uu(Math.Min(w * .94, Math.Max(w * .08, x)), w);
    private static double Techo(double x, double w) => Rim(x, w) - 42 - 100 * Uu(x, w);
    private static double Escala(double x, double w) => 1 + 2.3 * Uu(x, w);

    public void Resize(double w, double h)
    {
        _s = h / 768;
        double W = _w = w / _s;
        var gen = Rnd(1812);
        _gcx = W * .776; _ghw = Math.Min(188, W * .14); _bx = W * .7613;
        double sx = W * .498, diezX = Math.Min(W * .275, sx - 280);

        var front = new List<Hincha>();
        for (double x = W * .09; x < W * .925; x += (22 + gen() * 9) * Escala(x, W))
            front.Add(new Hincha
            {
                X = x, Dy = -30 + gen() * 18, Ph = gen() * .9, Sz = (.98 + gen() * .5) * (.7 + .3 * Escala(x, W)),
                Pose = (int)(gen() * 4), Col = (int)(gen() * 4), Piel = (int)(gen() * 3),
            });
        _front = front.ToArray();
        for (int i = 0; i < _front.Length; i++)
        {
            ref var p = ref _front[i];
            // los que están delante del cartel o del 10 no levantan los brazos por encima de ellos
            double reach = 18 * p.Sz;
            p.Tapa = Math.Abs(p.X - sx) < 120 + reach || Math.Abs(p.X - (diezX + 77)) < 48 + reach;
            // algunos llevan bombo, paraguas o banderita (nada en alto delante del cartel ni del 10)
            if (i % 5 == 2) p.Extra = 1 + i / 5 % 3;
            if (p.Extra > 1 && (p.Tapa || Math.Abs(p.X - sx) < 140 || Math.Abs(p.X - W * .33) < 100)) p.Extra = 0;
        }

        var humo = new List<Humo>();
        foreach (var fx in (ReadOnlySpan<double>)[.13, .205, .63, .715, .885])
            for (int i = 0; i < 8; i++)
                humo.Add(new Humo { X = W * fx + (gen() - .5) * 26, Ph = i / 8.0 + gen() * .06, Col = humo.Count % 16 < 8 ? 0 : 1, D = (gen() - .5) * 90 });
        _humo = humo.ToArray();

        _polvo = new Polvo[70];
        for (int i = 0; i < 70; i++) _polvo[i] = new Polvo { K = gen(), O = gen() * 2 - 1, Ph = gen() * TAU, V = .2 + gen() * .8 };

        // x, y (arriba), ancho, alto, fase. En pantallas angostas, la de la derecha del cartel se corre para no taparlo.
        _flags =
        [
            new(W * .150, 392, 82, 50, 1.1, false), new(W * .405, 372, 74, 46, 2.7, false),
            new(W * .665, 368, 78, 48, .4, false), new(W * .862, 398, 84, 52, 3.6, false),
            new(W * .170, 476, 78, 48, 5.0, false), new(Math.Max(W * .590, sx + 126), 462, 112, 68, 1.9, false),
            new(W * .690, 488, 70, 44, 4.2, false), new(diezX, 398, 154, 96, 0, true),
        ];

        _conf = new Conf[260];
        for (int i = 0; i < 260; i++)
        {
            bool burst = i < 110; int side = i % 2 == 1 ? 1 : -1;
            _conf[i] = new Conf
            {
                Burst = burst, D = (int)(gen() * 3), Col = i % 3, Ph = gen() * TAU, Spin = 3 + gen() * 6, Sway = 8 + gen() * 26,
                T0 = burst ? 24.75 + gen() * .5 : 24.8 + gen() * 6,
                X = burst ? W * (side < 0 ? .3 : .93) : gen() * W * 1.04 - W * .02,
                Vx = burst ? -side * (60 + gen() * 420) : (gen() - .5) * 14,
                Vy = burst ? -(260 + gen() * 420) : 0,
            };
        }

        ReadOnlySpan<double> sitios = [.045, 205, .885, 150, .30, 105, .70, 92, .115, 120, .955, 420, .50, 170, .03, 320, .80, 230];
        _fw = new Fuego[16];
        for (int i = 0; i < 16; i++)
        {
            int n = i % 9 * 2;
            _fw[i] = new Fuego
            {
                T0 = 25 + i * .72 + gen() * .3, X = W * sitios[n] + (gen() - .5) * 30, Y = sitios[n + 1] + (gen() - .5) * 30,
                R = 46 + gen() * 34, Col = i % 3, Ph = gen() * TAU,
            };
            if (_fw[i].X > W * .93 && _fw[i].Y > 360) { _fw[i].Y = 250; _fw[i].R = 40; }
        }

        _twk = new Titila[46];
        for (int i = 0; i < 46; i++) _twk[i] = new Titila { X = gen() * W, Y = 8 + gen() * 270, Ph = gen() * TAU, F = (3 + (int)(gen() * 9)) / P };

        ArmarFijos(W);
        Array.Clear(_pliegues);
        ArmarHinchada();
    }

    // ---------------- capa móvil ----------------

    public void Draw(Lienzo c, double w, double h, double tt)
    {
        double W = _w, t = (tt % P + P) % P, E = Energia(t);
        c.save(); c.scale(_s, _s);

        // estrellas del cielo que titilan despacio
        c.fillStyle = "#ffffff";
        foreach (var p in _twk)
        {
            c.globalAlpha = .25 + .55 * (.5 + .5 * Math.Sin(t * TAU * p.F + p.Ph));
            c.fillRect(p.X, p.Y, 1.8, 1.8);
        }
        c.globalAlpha = 1;
        Fuegos(c, t);

        for (int i = 0; i < _flags.Length; i++) Flamear(c, i, t, E);
        Hinchas(c, t, E, W);
        Bengalas(c, t, W);
        Vallado(c, true);

        // silencio: baja toda la escena y, un poco más, el estadio
        double q = Ease(14, 16.5, t) * (1 - Ease(24.6, 25.3, t));
        if (q > 0)
        {
            // lo mismo que dos capas (.42 en todo y .45 más en el estadio), pintando cada píxel una sola vez
            c.fillStyle = Lienzo.Rgba(2, 7, 22, .42 * q); c.fill(_fuera);
            c.fillStyle = Lienzo.Rgba(2, 7, 22, 1 - (1 - .42 * q) * (1 - .45 * q)); c.fill(_contorno);
        }

        Arco(c, t);
        if (q > 0)
        {
            Haz(c, t, q, W);
            c.save(); c.translate(_bx, BY + 14); c.scale(1, .26); c.globalAlpha = q;
            c.fillStyle = _halo[1]; c.fillRect(-100, -100, 200, 200); c.restore();
        }
        Equipo(c, t);
        Tiro(c, t);
        // destello suave del gol
        double gol = Ease(24.65, 25, t) * (1 - Ease(25.2, 27, t));
        if (gol > 0) { c.save(); c.translate(Tx, Ty); c.scale(2, 2); c.globalAlpha = gol * .7; Luz(c, _halo[1]); c.restore(); }
        Estrellas(c, t, W);
        Papelitos(c, t);
        c.restore();
    }

    private static double Energia(double t)
    {
        if (t < 14) return 1;
        if (t < 24.7) return Lerp(1, .04, Ease(14, 15.8, t));
        if (t < 36) return Lerp(.04, 1.7, Ease(24.7, 25.2, t));
        return Lerp(1.7, 1, Ease(36, 40, t));
    }

    // ---------------- degradados (en coordenadas propias: se crean una vez) ----------------

    private readonly Degradado _sombra = Sombra(), _estrella = Estrella(), _oro = Radial(Disco, (0, "rgba(255,214,100,.75)"), (.35, "rgba(255,196,70,.24)"), (1, "rgba(255,196,70,0)"));
    private readonly Degradado[] _humoG = [Nube("130,200,245"), Nube("240,248,255")];
    private readonly Degradado[] _halo = [Halo("120,200,255"), Halo("220,235,255"), Halo("255,205,100")];

    private static Degradado Radial(double r, params (double O, string C)[] stops)
    {
        var g = new Degradado(0, 0, 0, 0, 0, r);
        foreach (var (o, col) in stops) g.addColorStop(o, col);
        return g;
    }
    private static Degradado Nube(string rgb) => Radial(Disco, (0, $"rgba({rgb},.75)"), (.55, $"rgba({rgb},.38)"), (1, $"rgba({rgb},0)"));
    private static Degradado Halo(string rgb) => Radial(Disco, (0, $"rgba({rgb},.55)"), (.5, $"rgba({rgb},.16)"), (1, $"rgba({rgb},0)"));
    private static Degradado Sombra()
    {
        var g = new Degradado(-3, -4, 1, 0, 0, 11);
        g.addColorStop(0, "rgba(255,255,255,.15)"); g.addColorStop(.6, "rgba(20,40,80,0)"); g.addColorStop(1, "rgba(10,25,60,.55)");
        return g;
    }
    private static Degradado Estrella()
    {
        var g = new Degradado(0, -31, 0, 26);
        g.addColorStop(0, "#fff1b8"); g.addColorStop(.5, ORO); g.addColorStop(1, "#d9961c");
        return g;
    }

    /// <summary>Radio de los halos: algo menos que en el boceto (90), que cada píxel con degradado cuesta.</summary>
    private const double Disco = 80;

    /// <summary>Halo en el origen actual.</summary>
    private static void Luz(Lienzo c, Degradado g) { c.fillStyle = g; c.beginPath(); c.arc(0, 0, Disco, 0, TAU); c.fill(); }

    private static void Ell(Lienzo c, double x, double y, double rx, double ry, Estilo fill)
    {
        c.fillStyle = fill; c.beginPath(); c.ellipse(x, y, rx, ry, 0, 0, TAU); c.fill();
    }

    private static void Poly(Lienzo c, ReadOnlySpan<double> pts, Estilo fill)
    {
        c.fillStyle = fill; c.beginPath(); c.moveTo(pts[0], pts[1]);
        for (int i = 2; i < pts.Length; i += 2) c.lineTo(pts[i], pts[i + 1]);
        c.closePath(); c.fill();
    }

    private static void Poly(Trazado t, ReadOnlySpan<double> pts)
    {
        t.moveTo(pts[0], pts[1]);
        for (int i = 2; i < pts.Length; i += 2) t.lineTo(pts[i], pts[i + 1]);
        t.closePath();
    }

    // ---------------- banderas ----------------

    private const int N = 10;
    private const int Fases = 20;                        // la tela repite cada segundo: un degradado por cuadro
    private readonly Degradado?[] _pliegues = new Degradado?[8 * Fases];

    private void Flamear(Lienzo c, int n, double t, double E)
    {
        var f = _flags[n];
        double amp = f.H * .13 * (.35 + .65 * Math.Min(1, E)) * (E > 1 ? 1.2 : 1);
        double w1 = TAU * 42 / P;
        Span<double> ys = stackalloc double[N + 1], xs = stackalloc double[N + 1];
        for (int i = 0; i <= N; i++)
        {
            double k = (double)i / N, fase = k * 7.2 - t * w1 + f.Ph;
            ys[i] = Math.Sin(fase) * amp * (.15 + k) + k * k * f.H * .1;
            xs[i] = f.X + k * f.W + Math.Cos(fase) * amp * .25 * k;
        }
        double mx = Math.Sin(t * w1 * .25 + f.Ph) * 2;
        // asta
        c.strokeStyle = "#d9c28a"; c.lineWidth = 2.6; c.lineCap = "round";
        c.beginPath(); c.moveTo(f.X, f.Y - 5); c.lineTo(f.X - 7 + mx, f.Y + f.H + 34); c.stroke();
        c.fillStyle = "#f1f7fc"; c.beginPath(); FranjaTela(c, xs, ys, f, 0, 1); c.fill();
        c.fillStyle = "#62bbee"; c.beginPath(); FranjaTela(c, xs, ys, f, 0, .333); FranjaTela(c, xs, ys, f, .667, 1); c.fill();
        if (f.Diez)
        {
            int i = N >> 1;
            double ang = Math.Atan2(ys[i + 1] - ys[i - 1], xs[i + 1] - xs[i - 1]);
            c.save(); c.translate(xs[i], f.Y + ys[i] + f.H * .52); c.transform(1, Math.Tan(ang), 0, 1, 0, 0);
            // el Lienzo convierte el texto a contorno una sola vez y lo reutiliza
            c.font = "86px 'Bebas Neue', sans-serif"; c.textAlign = "center"; c.textBaseline = "middle";
            c.lineJoin = "round"; c.lineWidth = 5; c.strokeStyle = "#d8a526"; c.strokeText("10", 0, 3);
            c.fillStyle = "#0d2244"; c.fillText("10", 0, 3); c.restore();
        }
        // pliegues: luz y sombra según la pendiente de la tela, en un solo relleno
        int fase0 = (int)Math.Floor(t * Fases + .5) % Fases;
        var luz = _pliegues[n * Fases + fase0] ??= Pliegues(c, f, fase0 * TAU / Fases);
        c.save();
        c.globalAlpha = Math.Min(1, amp / (f.H * .13));
        c.fillStyle = luz; c.beginPath(); FranjaTela(c, xs, ys, f, 0, 1); c.fill();
        c.restore();
    }

    /// <summary>Sombra donde la tela baja hacia el viento y brillo donde sube, con la onda a amplitud 1.</summary>
    private static Degradado Pliegues(Lienzo c, in Bandera f, double giro)
    {
        var b = f;
        double Y(double k) => Math.Sin(k * 7.2 - giro + b.Ph) * b.H * .13 * (.15 + k) + k * k * b.H * .1;
        var g = c.createLinearGradient(f.X, 0, f.X + f.W, 0);
        for (int i = 0; i < N; i++)
        {
            double m = (Y((i + 1.0) / N) - Y((double)i / N)) / (f.W / N), a = Math.Min(.42, Math.Abs(m) * .55);
            g.addColorStop((i + .5) / N, m > 0 ? Lienzo.Rgba(4, 18, 48, a) : Lienzo.Rgba(255, 255, 255, a * .55));
        }
        return g;
    }

    private static void FranjaTela(Lienzo c, ReadOnlySpan<double> xs, ReadOnlySpan<double> ys, in Bandera f, double a, double b)
    {
        c.moveTo(xs[0], f.Y + ys[0] + a * f.H);
        for (int i = 1; i <= N; i++) c.lineTo(xs[i], f.Y + ys[i] + a * f.H);
        for (int i = N; i >= 0; i--) c.lineTo(xs[i], f.Y + ys[i] + b * f.H);
        c.closePath();
    }

    // ---------------- bengalas ----------------

    // humo celeste y blanco
    private void Bengalas(Lienzo c, double t, double W)
    {
        double a = Ease(25, 27, t) * (1 - Ease(36, 40, t));
        if (a <= 0) return;
        for (int i = 0; i < _humo.Length; i++)
        {
            if (i % 8 % 3 == 2) continue;   // 6 nubes por bengala en vez de 8: cada una cuesta su área
            var p = _humo[i];
            double k = (((t - 25) / 4.2 + p.Ph) % 1 + 1) % 1, R = 18 + k * 66;
            c.save(); c.translate(p.X + p.D * k * k + Math.Sin(k * 7 + p.Ph * 20) * 9, Piso(p.X, W) - 44 - k * 175);
            c.scale(R / 90, R / 90); c.globalAlpha = a * Math.Sin(Math.PI * k) * .68;
            Luz(c, _humoG[p.Col]); c.restore();
        }
        for (int i = 0; i < _humo.Length; i += 8)
        {
            var p = _humo[i];
            double y = Piso(p.X, W) - 40;
            c.save(); c.translate(p.X, y); c.scale(.22, .22); c.globalAlpha = a * (.85 + .15 * Math.Sin(t * 7 + i));
            Luz(c, _halo[1]); c.restore();
            c.globalAlpha = a; Ell(c, p.X, y, 2.4, 2.4, "#ffffff");
        }
        c.globalAlpha = 1;
    }

    // ---------------- arco ----------------

    private readonly Trazado _red1 = new(), _red2 = new();
    private double _redHit = double.NaN;

    /// <summary>Punto de la red: u (ancho 0..1), v (alto 0..1), k (profundidad: 0 frente, 1 fondo).</summary>
    private Point Red(double u, double v, double k, double hit)
    {
        double hw = Lerp(_ghw, _ghw * .86, k);
        double x = _gcx - hw + u * hw * 2, y = Lerp(Lerp(GTop, BTop, k), Lerp(GBase, BBase, k), v);
        if (k > .5) y += Math.Sin(Math.PI * u) * 4 * v * (1 - v) * 4;   // panza de la red
        if (hit != 0)
        {
            double dx = x - Tx, dy = y - Ty, q = Math.Exp(-(dx * dx + dy * dy) / 3600) * hit * k;
            x += q * 14 - dx * q * .006; y -= q * 20 + dy * q * .006;
        }
        return new Point(x, y);
    }

    private static void Tramo(Trazado t, int j, Point p) { if (j > 0) t.lineTo(p.X, p.Y); else t.moveTo(p.X, p.Y); }

    // Quieta, casi todos sus hilos son rectos: los verticales y horizontales se pintan como rectángulos de 1 de
    // grosor y el resto suelto (un trazado con toda la red cuesta el triple). La panza del fondo, una curva por hilo.
    private void RedQuieta(Lienzo c)
    {
        const int NU = 26, NV = 10;
        var fondo = (Estilo)"rgba(225,240,255,.48)";
        var resto = (Estilo)"rgba(225,240,255,.36)";
        c.fillStyle = fondo; c.strokeStyle = fondo;
        for (int i = 0; i <= NU; i++) Hilo(c, Red((double)i / NU, 0, 1, 0), Red((double)i / NU, 1, 1, 0));
        for (int j = 0; j <= NV; j++)
        {
            Point a = Red(0, (double)j / NV, 1, 0), m = Red(.5, (double)j / NV, 1, 0), b = Red(1, (double)j / NV, 1, 0);
            if (j == 0 || j == NV) Hilo(c, a, b);
            else { c.beginPath(); c.moveTo(a.X, a.Y); c.quadraticCurveTo(m.X, 2 * m.Y - a.Y, b.X, b.Y); c.stroke(); }
        }
        c.fillStyle = resto; c.strokeStyle = resto;
        // techo
        for (int i = 0; i <= NU; i++) Linea(c, Red((double)i / NU, 0, 0, 0), Red((double)i / NU, 0, 1, 0));
        for (int j = 0; j <= 3; j++) Hilo(c, Red(0, 0, j / 4.0, 0), Red(1, 0, j / 4.0, 0));
        // laterales
        for (int u = 0; u <= 1; u++)
        {
            for (int i = 0; i <= NV; i++) Linea(c, Red(u, (double)i / NV, 0, 0), Red(u, (double)i / NV, 1, 0));
            for (int i = 0; i <= 4; i++) Hilo(c, Red(u, 0, i / 4.0, 0), Red(u, 1, i / 4.0, 0));
        }
    }

    private static void Linea(Lienzo c, Point a, Point b) => c.strokeLine(a.X, a.Y, b.X, b.Y);

    /// <summary>Hilo horizontal o vertical de 1 de grosor, como rectángulo.</summary>
    private static void Hilo(Lienzo c, Point a, Point b) => c.fillRect(Math.Min(a.X, b.X) - .5, Math.Min(a.Y, b.Y) - .5, Math.Abs(b.X - a.X) + 1, Math.Abs(b.Y - a.Y) + 1);

    /// <summary>La red solo se rearma mientras se mueve; quieta, se reutiliza.</summary>
    private void ArmarRed(double hit)
    {
        if (hit == _redHit) return;
        _redHit = hit;
        const int NU = 26, NV = 10;
        _red1.Clear(); _red2.Clear();
        // fondo, techo y laterales
        if (hit != 0)
        {
            for (int i = 0; i <= NU; i++) for (int j = 0; j <= NV; j++) Tramo(_red1, j, Red((double)i / NU, (double)j / NV, 1, hit));
            for (int j = 0; j <= NV; j++) for (int i = 0; i <= NU; i++) Tramo(_red1, i, Red((double)i / NU, (double)j / NV, 1, hit));
            for (int i = 0; i <= NU; i++) for (int j = 0; j <= 4; j++) Tramo(_red2, j, Red((double)i / NU, 0, j / 4.0, hit));
            for (int j = 0; j <= 3; j++) for (int i = 0; i <= NU; i++) Tramo(_red2, i, Red((double)i / NU, 0, j / 4.0, hit));
            for (int u = 0; u <= 1; u++)
            {
                for (int i = 0; i <= NV; i++) for (int j = 0; j <= 4; j++) Tramo(_red2, j, Red(u, (double)i / NV, j / 4.0, hit));
                for (int i = 0; i <= 4; i++) for (int j = 0; j <= NV; j++) Tramo(_red2, j, Red(u, (double)j / NV, i / 4.0, hit));
            }
        }
    }

    /// <summary>Palos y travesaño con puntas redondas, de grosor <paramref name="an"/>.</summary>
    private void Palos(Lienzo c, double an, double dx, string color)
    {
        double r = an / 2, izq = _gcx - _ghw + dx, der = _gcx + _ghw + dx, arriba = GTop + dx;
        c.fillStyle = color;
        c.fillRect(izq - r, arriba, an, GBase - arriba); c.fillRect(der - r, arriba, an, GBase - arriba);
        c.fillRect(izq, arriba - r, der - izq, an);
        Ell(c, izq, arriba, r, r, color); Ell(c, der, arriba, r, r, color);
        Ell(c, izq, GBase, r, r, color); Ell(c, der, GBase, r, r, color);
    }

    private void Arco(Lienzo c, double t)
    {
        double dt = t - 24.7, hit = dt > -.05 && dt < 3 ? Math.Exp(-dt * 2.2) * Math.Cos(dt * 9) * Ease(-.05, .12, dt) * 1.5 : 0;
        Ell(c, _gcx, BBase + 14, _ghw * 1.05, 17, "rgba(0,25,14,.28)");
        ArmarRed(hit);
        c.lineCap = "butt"; c.lineJoin = "miter"; c.lineWidth = 1;
        if (hit == 0) RedQuieta(c);
        else
        {
            c.strokeStyle = "rgba(225,240,255,.48)"; c.stroke(_red1);
            c.strokeStyle = "rgba(225,240,255,.36)"; c.stroke(_red2);
        }
        c.lineCap = "round"; c.lineJoin = "round";
        c.strokeStyle = "rgba(200,220,240,.75)"; c.lineWidth = 2;
        // estructura trasera
        Point a = Red(0, 0, 1, hit), b = Red(1, 0, 1, hit), d = Red(0, 1, 1, hit), e = Red(1, 1, 1, hit);
        c.strokeLine(_gcx - _ghw, GTop, a.X, a.Y); Linea(c, a, d); c.strokeLine(d.X, d.Y, _gcx - _ghw, GBase);
        c.strokeLine(_gcx + _ghw, GTop, b.X, b.Y); Linea(c, b, e); c.strokeLine(e.X, e.Y, _gcx + _ghw, GBase);
        Palos(c, 9, 0, "#9fb6cc");
        Palos(c, 6, -.8, "#ffffff");
    }

    // ---------------- pelota ----------------

    private static readonly Trazado Pentagonos = ArmarPentagonos(), Costuras = ArmarCosturas();

    // pelota de radio 1
    private static Trazado ArmarPentagonos()
    {
        var t = new Trazado();
        void Pent(double px, double py, double pr, double rot)
        {
            for (int i = 0; i < 5; i++)
            {
                double x = px + Math.Cos(rot + i * TAU / 5) * pr, y = py + Math.Sin(rot + i * TAU / 5) * pr;
                if (i == 0) t.moveTo(x, y); else t.lineTo(x, y);
            }
            t.closePath();
        }
        Pent(0, 0, .36, -Math.PI / 2);
        for (int i = 0; i < 5; i++) { double an = -Math.PI / 2 + i * TAU / 5; Pent(Math.Cos(an) * .83, Math.Sin(an) * .83, .2, an + Math.PI); }
        return t;
    }

    private static Trazado ArmarCosturas()
    {
        var t = new Trazado();
        for (int i = 0; i < 5; i++)
        {
            double an = -Math.PI / 2 + i * TAU / 5;
            t.moveTo(Math.Cos(an) * .36, Math.Sin(an) * .36); t.lineTo(Math.Cos(an) * .72, Math.Sin(an) * .72);
        }
        return t;
    }

    private void Pelota(Lienzo c, double x, double y, double r, double giro, double a)
    {
        if (a <= 0) return;
        c.save(); c.globalAlpha = a; c.translate(x, y);
        Ell(c, 0, 0, r, r, "#f7fbff");
        c.save(); c.rotate(giro); c.scale(r, r);
        c.fillStyle = "#14233f"; c.fill(Pentagonos);
        c.strokeStyle = "#7d8ea8"; c.lineWidth = .07; c.stroke(Costuras);
        c.restore();
        c.fillStyle = _sombra; c.scale(r / 10, r / 10); c.beginPath(); c.arc(0, 0, 10, 0, TAU); c.fill();
        c.restore();
    }

    /// <summary>Posición y radio de la pelota en el penal (k de 0 a 1).</summary>
    private (double X, double Y, double R) Vuelo(double k)
    {
        double mx = Lerp(_bx, Tx, .25) - 70, my = 545, m = 1 - k;
        return (m * m * _bx + 2 * m * k * mx + k * k * Tx, m * m * BY + 2 * m * k * my + k * k * Ty, Lerp(BR, BTr, k));
    }

    private void Tiro(Lienzo c, double t)
    {
        // estela: queda un instante después del gol
        if (t >= 24 && t < 25.5)
        {
            double cab = Math.Min(1, (t - 24) / .7), al = 1 - Ease(24.7, 25.5, t);
            Span<double> pts = stackalloc double[19 * 4];
            for (int capa = 0; capa < 2; capa++)
            {
                double grueso = capa == 0 ? 1.25 : .6;
                for (int i = 0; i <= 18; i++)
                {
                    double k = cab * i / 18;
                    var (x, y, r) = Vuelo(k);
                    var (x2, y2, _) = Vuelo(Math.Min(1, k + .02));
                    var (x1, y1, _) = Vuelo(Math.Max(0, k - .02));
                    double n = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
                    if (n == 0) n = 1;
                    double a = r * grueso * Math.Pow(i / 18.0, 1.4);
                    int d = (37 - i) * 2;   // el otro borde, de vuelta
                    pts[i * 2] = x - (y2 - y1) / n * a; pts[i * 2 + 1] = y + (x2 - x1) / n * a;
                    pts[d] = x + (y2 - y1) / n * a; pts[d + 1] = y - (x2 - x1) / n * a;
                }
                c.globalAlpha = (capa == 0 ? .34 : .75) * al; Poly(c, pts, capa == 0 ? CEL : "#ffffff");
            }
            c.globalAlpha = 1;
        }
        if (t >= 24 && t < 24.7)
        {
            double k = (t - 24) / .7;
            var (x, y, r) = Vuelo(k);
            c.save(); c.translate(x, y); c.scale(.4, .4); Luz(c, _halo[1]); c.restore();
            Pelota(c, x, y, r, k * 17, 1);
        }
        else if (t >= 24.7 && t < 39)
        {
            double k = Ease(24.85, 25.7, t), bote = t > 25.7 && t < 26.3 ? Math.Sin((t - 25.7) / .6 * Math.PI) * 9 : 0;
            double x = Tx - k * 22, y = Lerp(Ty, BBase - 8, k * k) - bote;
            Pelota(c, x, y, BTr + k, 17 + k * 3, 1 - Ease(37, 38.6, t));
        }
        else
        {
            double a = t < 24 ? 1 : Ease(39.2, 40.8, t);
            c.globalAlpha = a; Ell(c, _bx + 3, BY + BR - 1, BR * 1.2, 4.5, "rgba(0,25,14,.45)"); c.globalAlpha = 1;
            Pelota(c, _bx, BY, BR, 0, a);
        }
    }

    // ---------------- reflector del silencio ----------------

    // haz que nace en un reflector del techo y busca la pelota, con polvo en el aire
    private void Haz(Lienzo c, double t, double q, double W)
    {
        double x0 = W * .73, y0 = Rim(x0, W) - 34, x1 = _bx, y1 = BY + 14;
        c.globalAlpha = q;
        for (int i = 0; i < _conos.Length; i++) { c.fillStyle = _haz[i]!; c.fill(_conos[i]); }
        c.fillStyle = "#eaf6ff";
        foreach (var p in _polvo)
        {
            double k = (p.K + t * p.V * .025) % 1, an = 6 + k * 70;
            c.globalAlpha = q * (.25 + .45 * (.5 + .5 * Math.Sin(t * p.V * 2 + p.Ph))) * (1 - Math.Abs(p.O));
            c.beginPath(); c.arc(Lerp(x0, x1, k) + p.O * an + Math.Sin(t * p.V + p.Ph) * 4, Lerp(y0, y1, k), .8 + p.V, 0, TAU); c.fill();
        }
        c.globalAlpha = q;
        c.save(); c.translate(x0, y0); c.scale(.8, .8); Luz(c, _halo[1]); c.restore();
        for (int i = -2; i <= 2; i++) Ell(c, x0 + i * 7, y0, 2.8, 2.6, "#ffffff");
        c.globalAlpha = 1;
    }

    // ---------------- festejo ----------------

    private readonly Trazado[] _papel = Enumerable.Range(0, 9).Select(_ => new Trazado()).ToArray();   // por distancia y color

    private void Papelitos(Lienzo c, double t)
    {
        if (t < 24.75 || t > 40) return;
        double fade = 1 - Ease(37, 40, t);
        foreach (var tr in _papel) tr.Clear();
        foreach (var p in _conf)
        {
            double a = t - p.T0; if (a < 0) continue;
            double esc = .62 + p.D * .34, v = 46 + p.D * 30, x, y;
            if (p.Burst)
            {
                double q = (1 - Math.Exp(-a * 1.9)) / 1.9;
                x = p.X + p.Vx * q; y = 600 + p.Vy * q + v * (a - q);
            }
            else { x = p.X + p.Vx * a; y = -20 + v * 1.5 * a; }
            x += Math.Sin(a * 1.7 + p.Ph) * p.Sway * Math.Min(1, a);
            if (y > 775) { if (t > 35.5) continue; y = (y + 20) % 795 - 20; }
            double rot = p.Ph + a * p.Spin * .5, cs = Math.Cos(rot), sn = Math.Sin(rot);
            double lx = 5.2 * esc, ly = (.6 + 2.8 * Math.Abs(Math.Sin(p.Ph + a * p.Spin))) * esc;
            Poly(_papel[p.D * 3 + p.Col],
                [x + cs * lx - sn * ly, y + sn * lx + cs * ly, x - cs * lx - sn * ly, y - sn * lx + cs * ly,
                 x - cs * lx + sn * ly, y - sn * lx - cs * ly, x + cs * lx + sn * ly, y + sn * lx - cs * ly]);
        }
        for (int i = 0; i < 9; i++)
        {
            c.globalAlpha = fade * (.62 + i / 3 * .19);
            c.fillStyle = (i % 3) switch { 0 => CEL, 1 => "#ffffff", _ => ORO };
            c.fill(_papel[i]);
        }
        c.globalAlpha = 1;
    }

    private void Fuegos(Lienzo c, double t)
    {
        c.lineCap = "round";
        Span<double> pts = stackalloc double[60];
        foreach (var f in _fw)
        {
            double a = t - f.T0; if (a < 0 || a > 2.3) continue;
            double R = f.R * (1 - Math.Exp(-a * 2.6)), al = Ease(0, .3, a) * (1 - Ease(.9, 2.3, a));
            c.save(); c.translate(f.X, f.Y);
            c.globalAlpha = al * .8; c.scale(f.R / 70, f.R / 70); Luz(c, _halo[f.Col]);
            c.restore();
            var col = f.Col switch { 0 => "#9bdcff", 1 => "#ffffff", _ => "#ffdc7a" };
            c.globalAlpha = al; c.strokeStyle = col; c.fillStyle = col;
            c.lineWidth = 1.7;
            for (int i = 0; i < 30; i++)
            {
                double an = f.Ph + i * TAU / 30, m = i % 2 == 1 ? 1 : .68, cs = Math.Cos(an) * m, sn = Math.Sin(an) * m, cae = a * a * 7;
                c.strokeLine(f.X + cs * R * .62, f.Y + sn * R * .62 + cae * .6, f.X + cs * R, f.Y + sn * R + cae);
                pts[i * 2] = f.X + cs * R; pts[i * 2 + 1] = f.Y + sn * R + cae;
            }
            for (int i = 0; i < 60; i += 2) { c.beginPath(); c.arc(pts[i], pts[i + 1], 1.9, 0, TAU); c.fill(); }
        }
        c.globalAlpha = 1;
    }

    private static readonly Trazado Punta = ArmarPunta(31, 13.2), PuntaChica = ArmarPunta(14, 6), Rayos = ArmarRayos();

    private static Trazado ArmarPunta(double r, double ri)
    {
        var t = new Trazado();
        for (int i = 0; i < 10; i++) { double an = -Math.PI / 2 + i * Math.PI / 5, q = i % 2 == 1 ? ri : r; t.lineTo(Math.Cos(an) * q, Math.Sin(an) * q); }
        t.closePath();
        return t;
    }

    private static Trazado ArmarRayos()
    {
        var t = new Trazado();
        for (int j = 0; j < 10; j++)
        {
            double an = (j + 1) * TAU / 10, cs = Math.Cos(an), sn = Math.Sin(an), largo = j % 2 == 1 ? 50 : 76;
            Poly(t, [-2.6 * cs, -2.6 * sn, largo * sn, -largo * cs, 2.6 * cs, 2.6 * sn]);
        }
        return t;
    }

    private void Estrellas(Lienzo c, double t, double W)
    {
        ReadOnlySpan<double> xs = [W - 56, W - 34, W - 56], ys = [286, 198, 110];
        for (int i = 0; i < 3; i++)
        {
            double t0 = 29 + i * 2, a = Ease(t0, t0 + .9, t) * (1 - Ease(38, 41, t));
            if (a <= 0) continue;
            double k = Clamp((t - t0) / .9), esc = 1 + Math.Sin(k * Math.PI) * .35;
            c.save(); c.translate(xs[i], ys[i]); c.globalAlpha = a;
            Luz(c, _oro);
            c.save(); c.rotate(t * TAU / P * 2 + i);
            c.fillStyle = "rgba(255,224,140,.22)"; c.fill(Rayos);
            c.restore(); c.scale(esc, esc);
            c.fillStyle = _estrella; c.fill(Punta);
            c.strokeStyle = "#fff6d2"; c.lineWidth = 1.6; c.lineJoin = "round"; c.stroke(Punta);
            c.fillStyle = "rgba(255,250,225,.75)"; c.fill(PuntaChica);
            c.restore();
        }
    }
}
