using System.Windows;
using System.Windows.Media;

namespace Specs.Controls;

/// <summary>
/// Skin «Buenos Aires de Noche»: la 9 de Julio mojada, el Obelisco y las marquesinas.
/// Buenos Aires de Noche. Todo se dibuja en unidades de 768 de alto; el ancho depende de la proporción.
/// Acá van los datos y la capa fija; la capa móvil está en BuenosAiresScene.Movil.cs.
/// </summary>
internal sealed partial class BuenosAiresScene : ISkinScene
{
    private const double HZ = 476, BOT = 768, D = BOT - HZ, TAU = Math.PI * 2;
    private const double EV = 35, EVDUR = 8;
    private const double ObBase = 508, ObH = 334, ObTip = 26;

    private sealed record Edificio(int Side, double A, double Z, double Top, string Col, string Low, int Cols, int Rows, bool Balc, string Roof);
    private sealed record Cartel(string Text, double X, double Y, double W, double H, Color Rgb, string Ink, double Size, string Font, bool Marq);
    private sealed record Estrella(double X, double Y, double F, double P);
    private sealed record Auto(double Off, bool Front, double Dur, double Ph, bool Taxi, string Col);
    private sealed record Mueble(double D, double Off, bool Tree, int Seed);
    private sealed record Destello(double D, double Off, double W, double F, double P, Color Col);
    private sealed record Peaton(double X0, double V, double Ph, double Y, double S, string Col, bool Coat, bool Hair);
    private sealed record Ventana(Point[] P, Trazado Forma, double Per, double Ph);
    private sealed record Tele(Point[] P, Trazado Forma, Trazado Silueta, double Ph);

    private double _w = 1366, _k = 1, _vx = 847, _tango, _cafe, _cafe2;
    private readonly List<Edificio> _edificios = new();
    private Cartel[] _carteles = Array.Empty<Cartel>();
    private Estrella[] _estrellas = Array.Empty<Estrella>();
    private Auto[] _autos = Array.Empty<Auto>(), _orden = Array.Empty<Auto>();
    private double[] _ordenD = Array.Empty<double>();
    private Mueble[] _muebles = Array.Empty<Mueble>();
    private Destello[] _destellos = Array.Empty<Destello>();
    private Peaton[] _peatones = Array.Empty<Peaton>();
    private readonly List<Ventana> _parpadeos = new();
    private readonly List<Tele> _teles = new();
    private readonly Dictionary<Color, Degradado> _halos = new();

    private static Func<double> Rng(long seed) => () => (seed = seed * 16807 % 2147483647) / 2147483647.0;
    private static double Clamp(double v, double a, double b) => v < a ? a : v > b ? b : v;
    private static double Smooth(double v) { v = Clamp(v, 0, 1); return v * v * (3 - 2 * v); }
    private static double Mod(double a, double b) => (a % b + b) % b;
    private static Color Rgb(byte r, byte g, byte b) => Color.FromRgb(r, g, b);

    // ---------------- datos (el «init» del .js) ----------------
    public void Resize(double w, double h)
    {
        _k = h / 768; _w = w / _k; _vx = Math.Floor(_w * .62 + .5);
        double W = _w;
        var r = Rng(91);
        _edificios.Clear();
        foreach (int side in new[] { -1, 1 })
        {
            double edge = side < 0 ? _vx + 40 : W - _vx + 40;   // hasta salir de la pantalla
            double a = side < 0 ? 150 : 140;
            for (int i = 0; a < edge; i++)
            {
                double z = Math.Min(a * (1.2 + r() * .1) + 14, edge + 90);
                double top = (side < 0 ? new[] { .3, .4, .25, .36, .28, .4, .33 } : new[] { .34, .26, .46, .32, .4, .3, .38 })[i % 7] + r() * .03;
                string col = new[] { "#2b2148", "#35243f", "#1f2147", "#3a2a4c", "#2a1c3c" }[(i * 2 + (side > 0 ? 1 : 0)) % 5];
                int cols = 3 + (int)(r() * 2), rows = 5 + (int)(r() * 3);
                string roof = (side < 0 ? new[] { "tank", "dome", "ant", "tank", "dome", "ant", "tank" } : new[] { "ant", "tank", "ant", "dome", "tank", "dome", "ant" })[i % 7];
                _edificios.Add(new Edificio(side, a, z, top, col, "#5a3348", cols, rows, i % 2 == (side < 0 ? 0 : 1), roof));
                a = z;
            }
        }

        Cartel Mk(string text, double fxw, double y, double wd, double ht, Color rgb, string ink, double size, string font = "Righteous", bool marq = false)
            => new(text, Math.Min(W - wd - 6, Math.Floor(W * fxw - wd / 2 + .5)), y, wd, ht, rgb, ink, size, font, marq);
        var carteles = new List<Cartel>
        {
            Mk("TEATRO ÓPALO", .285, 494, 214, 46, Rgb(255, 194, 71), "#fff3c8", 25, "Monoton", true),
            Mk("MILONGA", .862, 497, 132, 38, Rgb(255, 61, 129), "#ffd9e8", 21, "Monoton"),
            Mk("PIZZA|AL CORTE", .425, 463, 92, 42, Rgb(255, 92, 90), "#ffe4c8", 14),
            Mk("LIBROS", .765, 460, 76, 26, Rgb(90, 209, 255), "#e2f7ff", 15),
            Mk("CAFÉ", .955, 535, 78, 32, Rgb(76, 242, 160), "#e4fff0", 19),
        };
        if (W < 1100) carteles.RemoveAll(s => s.Text.Contains("PIZZA") || s.Text == "LIBROS");
        // en ventanas angostas los carteles suben, así ni los autos ni el colectivo los tapan
        _carteles = W < 1100 ? carteles.Select(s => s with { Y = s.Y - (s.Text == "CAFÉ" ? 60 : 75) }).ToArray() : carteles.ToArray();

        _estrellas = new Estrella[14];
        for (int i = 0; i < 14; i++) _estrellas[i] = new Estrella(r() * W, r() * 180, .6 + r() * 1.4, r() * 6);

        var autos = new List<Auto>();
        var carriles = new (double Off, bool Front, double Dur)[] { (-840, true, 11), (-610, true, 9), (-390, true, 13), (390, false, 12), (610, false, 10), (820, false, 14) };
        var chapa = new[] { "#3b4a7a", "#77808f", "#7a2c44", "#2d5a66" };
        for (int i = 0; i < carriles.Length; i++)
            for (int j = 0; j < 2; j++)
                autos.Add(new Auto(carriles[i].Off, carriles[i].Front, carriles[i].Dur, j * .5 + i * .23 + r() * .14, (i + j) % 3 == 0, chapa[(i + j * 3) % 4]));
        _autos = autos.ToArray();
        _orden = new Auto[_autos.Length];
        _ordenD = new double[_autos.Length];

        var muebles = new List<Mueble>();
        foreach (int k in new[] { -1, 1 })
        {
            muebles.Add(new Mueble(58, k * 265, false, 0)); muebles.Add(new Mueble(108, k * 255, false, 0));
            muebles.Add(new Mueble(82, k * 200, true, 11 + k)); muebles.Add(new Mueble(134, k * 185, true, 31 + k));
        }

        var luz = new[] { Rgb(0xff, 0xd9, 0xa8), Rgb(0xc6, 0xb2, 0xff), Rgb(0xff, 0x8f, 0xb8), Rgb(0x9f, 0xe3, 0xff) };
        _destellos = new Destello[70];
        for (int i = 0; i < 70; i++)
        {
            double d = 45 + r() * 170;
            _destellos[i] = new Destello(d, -1150 + r() * 2050, 4 + d * .12 * r(), 1 + r() * 2, r() * 6, luz[i % 4]);
        }

        var ropa = new[] { "#2a1f48", "#3b1f3a", "#1f2c46", "#382a3c" };
        var peatones = new Peaton[7];
        for (int i = 0; i < 7; i++)
        {
            double x0 = i * (W + 120) / 7 + r() * 70;
            peatones[i] = new Peaton(x0, (i % 2 == 1 ? -1 : 1) * (20 + i % 3 * 5), r() * 6, 718 + i % 3 * 4, .78 + i % 3 * .04, ropa[i % 4], i % 3 == 0, i % 3 == 1);
        }
        _peatones = peatones.OrderBy(p => p.Y).ToArray();
        _muebles = muebles.OrderBy(m => m.D).ToArray();

        _tango = Math.Floor(W * .815 + .5); _cafe = Math.Floor(W * .36 + .5); _cafe2 = Math.Floor(W * .505 + .5);
        // en ventanas angostas las mesas se corren para que la pareja de tango no tape a la gente sentada
        if (W < 1000) { _cafe = Math.Floor(W * .2 + .5); _cafe2 = Math.Min(_cafe2, _tango - 170); }

        PrepararMovil();
    }

    // ---------------- capa fija ----------------
    public void Still(Lienzo c, double w, double h)
    {
        _parpadeos.Clear(); _teles.Clear();
        var r = Rng(2024);
        c.save(); c.scale(_k, _k); c.lineCap = "butt";
        Cielo(c, r);
        Suelo(c, r);
        Plaza(c);
        // edificios de ambos lados, del fondo hacia adelante
        foreach (var b in _edificios) Building(c, b, r);
        // las ventanas animadas que quedan detrás de un cartel se descartan (si no, se dibujarían encima)
        _parpadeos.RemoveAll(v => Tapada(v.P));
        _teles.RemoveAll(v => Tapada(v.P));
        Obelisk(c);
        // faroles y palos borrachos del cantero (los autos circulan por fuera)
        foreach (var m in _muebles)
        {
            if (m.Tree) PaloBorracho(c, Gx(m.Off, m.D), HZ + m.D, m.D / D * 1.12, m.Seed);
            else Lamp(c, Gx(m.Off, m.D), HZ + m.D, m.D / D * 1.6, true);
        }
        Reflejos(c, r);
        // carteles (van enteros en la capa fija)
        foreach (var s in _carteles) { SignBoard(c, s); SignText(c, s); }
        Vereda(c);
        c.restore();
    }

    private bool Tapada(Point[] p) => _carteles.Any(g =>
        Math.Max(p[0].X, p[1].X) > g.X - 14 && Math.Min(p[0].X, p[1].X) < g.X + g.W + 14 &&
        Math.Max(p[0].Y, p[1].Y) > g.Y - 28 && Math.Min(p[2].Y, p[3].Y) < g.Y + g.H + 18);

    private void Cielo(Lienzo c, Func<double> r)
    {
        double W = _w, VX = _vx;
        Rect(c, 0, 0, W, HZ + 2, Lin(c, 0, 0, 0, HZ, (0, "#07071a"), (.3, "#100f2e"), (.55, "#231a48"), (.74, "#4a2755"), (.87, "#8a3f50"), (.95, "#c2663c"), (1, "#e58c42")));
        Glow(c, VX, HZ, W * .55, 210, Rgb(255, 146, 70), .45);
        Glow(c, VX - 40, HZ - 20, 260, 150, Rgb(255, 120, 140), .25);
        for (int i = 0; i < 70; i++)
        {
            double x = r() * W, y = r() * r() * 270;
            c.globalAlpha = .25 + r() * .55;
            double rx = .5 + r(), ry = .5 + r();
            Ell(c, x, y, rx, ry, "#dfe6ff");
        }
        c.globalAlpha = 1;
        // luna
        double mx = W * .815, my = 92;
        Glow(c, mx, my, 95, 95, Rgb(190, 200, 255), .42);
        Ell(c, mx, my, 25, 25, "#f4eedc");
        foreach (var (dx, dy, s) in new (double, double, double)[] { (-8, -6, 6), (7, 5, 8), (-4, 12, 4), (11, -10, 3.5) })
            Ell(c, mx + dx, my + dy, s, s * .85, "rgba(160,150,180,.28)");
        // nubes finas teñidas por la ciudad
        for (int i = 0; i < 24; i++)
        {
            double x = r() * W, y = 60 + r() * 320;
            bool warm = y > 230;
            double len = 90 + r() * 220;
            for (int j = 0; j < 4; j++)
            {
                double gx = x + (r() - .5) * len, gy = y + (r() - .5) * 14, rx = len * (.35 + r() * .3), ry = 4 + r() * 9;
                Glow(c, gx, gy, rx, ry, warm ? Rgb(232, 120, 118) : Rgb(112, 96, 170), warm ? .2 : .17);
            }
        }
        // dos planos de ciudad lejana
        foreach (var (col, hmin, hmax, step, lights) in new (string, double, double, double, string)[] { ("#4e2d52", 20, 105, 26, "#ffc98a"), ("#2a1d42", 10, 68, 34, "#ffd9a0") })
        {
            for (double x = -10; x < W + 20; x += step * (.6 + r() * .7))
            {
                double bw = step * (.7 + r() * .7);
                bool near = Math.Abs(x - VX) < 70;
                double bh = (hmin + r() * (hmax - hmin)) * (near ? .45 : 1);
                Rect(c, x, HZ - bh, bw, bh + 6, col);
                if (r() < .3) Rect(c, x + bw * .25, HZ - bh - 9, bw * .4, 10, col);
                if (r() < .18) Line(c, col, 1.2, x + bw / 2, HZ - bh, x + bw / 2, HZ - bh - 22);
                for (double y = HZ - bh + 5; y < HZ - 4; y += 7)
                    for (double xx = x + 3; xx < x + bw - 3; xx += 6)
                        if (r() < .2) Rect(c, xx, y, 2.2, 3, lights);
            }
        }
        Glow(c, VX, HZ, 300, 46, Rgb(255, 170, 90), .55);
    }

    // ---------------- suelo en perspectiva ----------------
    // off = desplazamiento lateral medido en el borde inferior; d = píxeles bajo el horizonte
    private double Gx(double off, double d) => _vx + off * d / D;

    private void Strip(Lienzo c, double a, double b, double d0, double d1, Estilo fill)
        => Poly(c, fill, Gx(a, d0), HZ + d0, Gx(b, d0), HZ + d0, Gx(b, d1), HZ + d1, Gx(a, d1), HZ + d1);

    private void Suelo(Lienzo c, Func<double> r)
    {
        double W = _w, VX = _vx;
        Rect(c, 0, HZ, W, BOT - HZ, Lin(c, 0, HZ, 0, BOT, (0, "#4d2c43"), (.12, "#2c1d38"), (.5, "#17132e"), (1, "#0d0c22")));
        // veredas de los costados
        foreach (int side in new[] { -1, 1 })
        {
            double off = side < 0 ? -1270 : 1010, borde = side < 0 ? -20 : W + 20;
            Poly(c, "#2a1f3c", VX, HZ, Gx(off, D * 3), HZ + D * 3, borde, HZ + D * 3, borde, HZ);
        }
        // calzada
        Poly(c, Lin(c, 0, HZ, 0, BOT, (0, "#5d3548"), (.15, "#271c3a"), (.6, "#151330"), (1, "#100f28")),
            VX, HZ, Gx(1010, D * 1.4), HZ + D * 1.4, Gx(-1270, D * 1.4), HZ + D * 1.4);
        // carriles
        foreach (double off in new double[] { -960, -720, -495, 495, 720, 900 })
            for (double d = 14; d < D; d *= 1.27) Strip(c, off - 5, off + 5, d, d * 1.13, "rgba(235,220,255,.38)");
        foreach (double off in new double[] { -1225, -285, 285, 980 }) Strip(c, off - 5, off + 5, 12, D, "rgba(255,200,120,.45)");
        // canteros centrales
        foreach (var (a, b) in new (double, double)[] { (-230, -55), (55, 230) })
        {
            Strip(c, a - 12, b + 12, 42, 142, "#6d566e");
            Strip(c, a, b, 43, 138, "#1b3a34");
            for (int i = 0; i < 70; i++)
            {
                double d = 46 + r() * 90, x = Gx(a + r() * (b - a), d);
                Ell(c, x, HZ + d, d / 26, d / 55, r() < .9 ? "#2b5a44" : "#d76a93");
            }
        }
        // senda peatonal
        for (double off = -1180; off < 960; off += 112) Strip(c, off, off + 58, 158, 193, "rgba(226,214,240,.52)");
        Strip(c, -1230, 970, 200, 203, "rgba(226,214,240,.4)");
    }

    // reflejos fijos del asfalto mojado: trazos verticales cortados
    private void Reflejos(Lienzo c, Func<double> r)
    {
        void Refl(double x, double y, double len, double wd, Color rgb, double a)
        {
            Glow(c, x, y + len * .35, wd * 1.5, len * .65, rgb, a * .55);
            for (double yy = y; yy < y + len; yy += 3 + r() * 4)
            {
                double k = 1 - (yy - y) / len, ww = wd * (.4 + r() * 1.1) * (.5 + k * .6);
                c.globalAlpha = a * k * .75;
                Rect(c, x - ww / 2 + (r() - .5) * wd * .7, yy, ww, 1.4, rgb);
            }
            c.globalAlpha = 1;
        }
        Refl(_vx + 1, 528, 190, 30, Rgb(255, 226, 178), .95);
        Color rosa = Rgb(255, 61, 129), ambar = Rgb(255, 194, 71), celeste = Rgb(90, 209, 255);
        foreach (var (fxw, y, len, rgb) in new (double, double, double, Color)[] {
            (.23, 640, 80, rosa), (.3, 612, 70, ambar), (.4, 575, 70, celeste), (.47, 552, 56, ambar), (.785, 558, 75, celeste),
            (.87, 590, 80, rosa), (.96, 625, 75, ambar), (.7, 527, 45, Rgb(255, 190, 110)), (.52, 530, 45, Rgb(255, 120, 150)) })
            Refl(_w * fxw, y, len, 16, rgb, .8);
        var tono = new[] { "#ffcf9a", "#b9a4ff", "#ff86b0", "#8fdcff" };
        for (int i = 0; i < 260; i++)
        {
            double d = 30 + r() * r() * (D - 30), x = Gx(-1200 + r() * 2150, d);
            c.globalAlpha = .06 + r() * .14;
            Rect(c, x, HZ + d, 3 + d * r() * .12, 1.2, tono[i % 4]);
        }
        c.globalAlpha = 1;
    }

    private void Vereda(Lienzo c)
    {
        double W = _w;
        Rect(c, 0, 696, W, 72, Lin(c, 0, 696, 0, BOT, (0, "#46345a"), (.2, "#2a2040"), (1, "#120f26")));
        Rect(c, 0, 693, W, 4, "#9a7a8c"); Rect(c, 0, 697, W, 3, "#1a1230");
        for (double x = -40; x < W + 60; x += 46) Line(c, "rgba(180,150,200,.13)", 1, x, 700, x + (x - _vx) * .14, BOT);
        foreach (double y in new double[] { 714, 736 }) Line(c, "rgba(180,150,200,.11)", 1, 0, y, W, y);
        Glow(c, _tango, 737, 130, 24, Rgb(255, 190, 100), .55);
        Glow(c, _cafe, 737, 130, 24, Rgb(255, 160, 90), .55);
        Glow(c, _cafe2, 737, 130, 24, Rgb(255, 160, 90), .55);
        LampGlow(c, _tango - 92, 735, .93);
        Glow(c, _tango, 665, 115, 105, Rgb(255, 184, 100), .42);
        Glow(c, _cafe, 684, 30, 26, Rgb(255, 190, 100), .7);
        Glow(c, _cafe2, 690, 30, 26, Rgb(255, 190, 100), .7);
    }

    // ---------------- edificios laterales ----------------
    // Los frentes siguen líneas que van al punto de fuga: dist = distancia horizontal a VX.
    private static double By(int side, double dist, double v, double top) => HZ + dist * (D / (side < 0 ? 1270 : 1010) * (1 - v) - top * v);
    private double Fx(int side, double dist) => _vx + side * dist;

    private void Building(Lienzo c, Edificio b, Func<double> r)
    {
        var (side, a, z, top) = (b.Side, b.A, b.Z, b.Top);   // a = extremo lejano, z = extremo cercano
        Point P(double dist, double v) => new(Fx(side, dist), By(side, dist, v, top));
        Point[] Cuadro(double d0, double d1, double v0, double v1) => new[] { P(d0, v0), P(d1, v0), P(d1, v1), P(d0, v1) };
        void Q(double d0, double d1, double v0, double v1, Estilo fill)
        {
            Point p0 = P(d0, v0), p1 = P(d1, v0), p2 = P(d1, v1), p3 = P(d0, v1);
            c.beginPath(); c.moveTo(p0.X, p0.Y); c.lineTo(p1.X, p1.Y); c.lineTo(p2.X, p2.Y); c.lineTo(p3.X, p3.Y); c.closePath();
            c.fillStyle = fill; c.fill();
        }
        void L(double d0, double v0, double d1, double v1, Estilo color, double lw)
        {
            Point p = P(d0, v0), q = P(d1, v1);
            Line(c, color, lw, p.X, p.Y, q.X, q.Y);
        }

        // medianera: pared ciega que mira hacia nosotros
        double xz = Fx(side, z), yt = By(side, z, 1, top), yb = By(side, z, 0, top);
        double mw = side * Math.Max(18, z * .16);
        Poly(c, Lin(c, 0, yt, 0, yb, (0, "#161333"), (1, "#2b1d38")), xz, yt, xz + mw, yt, xz + mw, yb, xz, yb);
        for (int i = 1; i < 4; i++) Line(c, "rgba(150,120,170,.10)", 1, xz + mw * i / 4, yt + 5, xz + mw * i / 4, yt + 30 + r() * 90);
        // frente
        Q(a, z, 0, 1, Lin(c, 0, By(side, z, 1, top), 0, By(side, z, 0, top), (0, b.Col), (.7, b.Col), (1, b.Low)));
        // cornisas y remate
        Q(a, z, .985, 1.02, "#5a4668"); Q(a, z, .965, .985, "#120f28");
        Q(a, z, .2, .215, "#6b4d5e");
        // planta baja: vidrieras encendidas
        var shop = new[] { "#ffb65c", "#ffd58a", "#ff8f6b", "#8fe3ff" }[(int)(r() * 4)];
        Q(a, z, 0, .17, "#1a1026");
        const int nv = 3;
        for (int i = 0; i < nv; i++)
        {
            double d0 = a + (z - a) * (i + .1) / nv, d1 = a + (z - a) * (i + .88) / nv;
            Q(d0, d1, .015, .13, shop);
            Q(d0, d1, .015, .055, "rgba(60,20,40,.55)");
            double m = (d0 + d1) / 2;
            L(m, .015, m, .13, "#3a1f30", Math.Max(.6, z / 400));
            Q(d0, d1, .132, .17, new[] { "#7d2646", "#22505e", "#6e4a1e" }[(int)(r() * 3)]);
        }
        // pisos con ventanas, balcones y persianas
        int cols = b.Cols, rows = b.Rows, people = 0;
        for (int j = 0; j < rows; j++)
        {
            double v0 = .25 + j * .71 / rows, v1 = v0 + .71 / rows * .66;
            for (int i = 0; i < cols; i++)
            {
                double d0 = a + (z - a) * (i + .22) / cols, d1 = a + (z - a) * (i + .74) / cols;
                Q(d0 - (d1 - d0) * .1, d1 + (d1 - d0) * .1, v0 - .006, v1 + .008, "rgba(120,96,140,.35)");
                bool lit = r() < .42;
                double kind = r();
                bool big = z > 260;
                var col = lit ? new[] { "#ffd27a", "#ffb45e", "#ffe7b0", "#f59a57", "#cfe6ff" }[(int)(r() * r() * 5)] : "#100e26";
                Q(d0, d1, v0, v1, col);
                double hv = v1 - v0, wd = d1 - d0, md2 = (d0 + d1) / 2;
                if (lit)
                {
                    if (kind < .16)
                    {   // cortina a media altura
                        Q(d0, d1, v0 + hv * (.4 + r() * .25), v1, "rgba(150,55,70,.72)");
                        L(d0 + wd * .3, v0 + hv * .65, d0 + wd * .3, v1, "rgba(60,20,40,.5)", 1);
                        L(d0 + wd * .7, v0 + hv * .65, d0 + wd * .7, v1, "rgba(60,20,40,.5)", 1);
                    }
                    else if (kind < .32)
                    {   // persiana americana
                        double low = v0 + hv * (.1 + r() * .45);
                        Q(d0, d1, low, v1, "#6b4a55");
                        for (double v = low + hv * .1; v < v1; v += hv * .14) L(d0, v, d1, v, "rgba(255,215,160,.5)", .8);
                    }
                    else if (kind < .42)
                    {   // cortinas corridas a los lados
                        Q(d0, d0 + wd * .25, v0, v1, "rgba(120,40,80,.75)"); Q(d1 - wd * .25, d1, v0, v1, "rgba(120,40,80,.75)");
                    }
                    else L(md2, v0, md2, v1, "rgba(50,20,40,.7)", 1);
                    var mid = P(md2, (v0 + v1) / 2);
                    if (z > 330 && r() < .35) Glow(c, mid.X, mid.Y, 18, 18, Rgb(255, 180, 90), .28);
                    if (big && people < 3 && kind > .5 && r() < .12)
                    {   // alguien asomado
                        people++;
                        var (px, py) = (P(md2, v0).X, P(md2, v0).Y);
                        double u = (py - P(md2, v1).Y) / 30;
                        Ell(c, px, py - 17 * u, 4.2 * u, 5 * u, "#2a1428");
                        Poly(c, "#2a1428", px - 9 * u, py, px - 7 * u, py - 9 * u, px - 2 * u, py - 13 * u, px + 3 * u, py - 13 * u, px + 8 * u, py - 8 * u, px + 9 * u, py);
                    }
                    else if (_parpadeos.Count < 16 && r() < .08)
                    {
                        var p = Cuadro(d0, d1, v0, v1);
                        double per = 9 + r() * 17, ph = r() * 30;
                        _parpadeos.Add(new Ventana(p, Forma(p), per, ph));
                    }
                }
                else if (kind < .2)
                {   // persiana de enrollar cerrada
                    double low = v0 + hv * r() * .4;
                    Q(d0, d1, low, v1, "#4a3854");
                    for (double v = low + hv * .12; v < v1; v += hv * .16) L(d0, v, d1, v, "#2c2040", 1);
                }
                else if (big && kind > .82 && _teles.Count < 3 && r() < .35)
                {   // televisor encendido (se anima)
                    var p = Cuadro(d0, d1, v0, v1);
                    Point h0 = P(d0 + wd * .55, v0), h1 = P(d0 + wd * .72, v0 + hv * .35);
                    var silueta = new Trazado();
                    Disco(silueta, h1.X, h1.Y, 2.6, 3);
                    Figura(silueta, h0.X - 3, h0.Y, h1.X, h1.Y + 2, h1.X + 5, h0.Y);
                    _teles.Add(new Tele(p, Forma(p), silueta, r() * 9));
                }
                else L(md2, v0, md2, v1, "rgba(130,120,180,.22)", 1);
                if (kind > .9) Q(d0 + wd * .1, d1 - wd * .35, v0 - .03, v0 - .005, "#8a7a94");   // aire acondicionado
                else if (kind > .82 && lit)
                    for (int k = 0; k < 3; k++) { var m = P(d0 + wd * (.2 + k * .3), v0); Ell(c, m.X, m.Y - 2, 3, 3, "#2f5a48"); }   // macetas
            }
            if (b.Balc && j % 2 == 0)
            {
                Q(a + 3, z - 3, v0 - .02, v0 - .008, "#7a5a72");
                int n = cols * 5;
                for (int i = 0; i <= n; i++)
                {
                    double dd = a + 3 + (z - a - 6) * i / n;
                    L(dd, v0 - .008, dd, v0 + .028, "#2a1c38", .8);
                }
                L(a + 3, v0 + .028, z - 3, v0 + .028, "#8c6a80", 1.1);
            }
        }
        // pilastras y borde iluminado por la avenida
        for (int i = 0; i <= cols; i++)
        {
            double dd = a + (z - a) * i / cols;
            L(dd, .2, dd, .97, "rgba(255,190,140,.07)", 2);
        }
        L(a, 0, a, 1, "rgba(255,160,110,.45)", 1.4);
        // azotea: cúpula, tanque o antena
        double md = a + (z - a) * .45, mx = Fx(side, md), my = By(side, md, 1.02, top), s = md / 500;
        if (b.Roof == "dome") Dome(c, mx, my, s);
        else if (b.Roof == "tank")
        {
            Line(c, "#0e0c22", 3 * s, mx - 14 * s, my + 3, mx - 14 * s, my - 18 * s);
            Line(c, "#0e0c22", 3 * s, mx + 14 * s, my + 3, mx + 14 * s, my - 18 * s);
            Rect(c, mx - 20 * s, my - 48 * s, 40 * s, 32 * s, "#1f1a3c");
            Rect(c, mx - 20 * s, my - 48 * s, 9 * s, 32 * s, "#3a2c50");
            Poly(c, "#171331", mx - 23 * s, my - 48 * s, mx, my - 62 * s, mx + 23 * s, my - 48 * s);
        }
        else
        {
            double h = 55 * s;
            Line(c, "#4b4070", 1.5, mx, my + 2, mx, my - h);
            for (int i = 1; i < 4; i++) Line(c, "#4b4070", 1, mx - 11 * s / i - 3, my - h * i / 3.6, mx + 11 * s / i + 3, my - h * i / 3.6);
            Ell(c, mx, my - h, 1.8, 1.8, "#ff5c7a");
        }
    }

    private void Dome(Lienzo c, double x, double y, double s)   // cúpula afrancesada
    {
        c.save(); c.translate(x, y); c.scale(s, s);
        Rect(c, -30, -30, 60, 34, "#3d2d4e");
        for (int i = -2; i <= 2; i++) { Rect(c, i * 11 - 3, -24, 6, 18, "#ffc978"); Ell(c, i * 11, -24, 3, 3, "#ffc978"); }
        Rect(c, -34, -34, 68, 5, "#7a5a72");
        c.beginPath(); c.moveTo(-28, -34); c.bezierCurveTo(-31, -66, -14, -78, 0, -80); c.bezierCurveTo(14, -78, 31, -66, 28, -34);
        c.fillStyle = Lin(c, -28, 0, 28, 0, (0, "#2b5560"), (.35, "#4d8a8c"), (1, "#173040")); c.fill();
        foreach (double k in new double[] { -16, -6, 6, 16 })
        {
            c.beginPath(); c.moveTo(k * 1.6, -35); c.quadraticCurveTo(k * 1.5, -66, 0, -80);
            c.strokeStyle = "rgba(190,230,220,.3)"; c.lineWidth = 1; c.stroke();
        }
        Ell(c, 0, -52, 6, 7, "#7a5a72"); Ell(c, 0, -52, 3.5, 4.5, "#ffd894");
        Rect(c, -7, -92, 14, 13, "#3d2d4e"); Rect(c, -2.5, -90, 5, 9, "#ffd894");
        Poly(c, "#2b5560", -10, -92, 0, -104, 10, -92);
        Line(c, "#c9a46a", 1.6, 0, -104, 0, -122); Ell(c, 0, -112, 2.5, 2.5, "#c9a46a");
        c.restore();
    }

    // ---------------- Obelisco ----------------
    private void Obelisk(Lienzo c)
    {
        double x = _vx, y0 = ObBase, y1 = y0 - ObH + ObTip, ya = y0 - ObH;
        Glow(c, x, y0 - 150, 130, 230, Rgb(255, 196, 130), .34);
        Glow(c, x, y0 - 30, 150, 90, Rgb(255, 210, 150), .5);
        // frente y cara lateral más oscura
        Poly(c, Lin(c, 0, y0, 0, ya, (0, "#fff6df"), (.25, "#ffe4b8"), (.7, "#e3bd9c"), (1, "#c2a0a0")), x - 21, y0, x + 11, y0, x + 8, y1, x - 13, y1);
        Poly(c, Lin(c, 0, y0, 0, ya, (0, "#c99c7c"), (.5, "#92737f"), (1, "#685874")), x + 11, y0, x + 24, y0, x + 17, y1, x + 8, y1);
        // punta
        Poly(c, Lin(c, 0, y1, 0, ya, (0, "#f2d3ad"), (1, "#c9a8a4")), x - 13, y1, x + 8, y1, x + 3, ya);
        Poly(c, "#776380", x + 8, y1, x + 17, y1, x + 3, ya);
        Line(c, "rgba(90,60,80,.55)", 1, x - 13, y1, x + 8, y1, x + 17, y1);
        Line(c, "#fffaf0", 1, x - 21, y0, x - 13, y1, x + 3, ya);
        Line(c, "rgba(255,240,215,.6)", 1, x + 11, y0, x + 8, y1);
        // juntas de piedra, ventanitas y puerta
        for (double y = y0 - 22; y > y1 + 8; y -= 19) Line(c, "rgba(120,80,80,.10)", 1, x - 20, y, x + 23, y);
        Rect(c, x - 5, y1 + 9, 5, 7, "#54405a"); Rect(c, x + 11, y1 + 10, 2.6, 6, "#3c2e4a");
        Poly(c, "#8a5f55", x - 9, y0, x - 9, y0 - 14, x - 5, y0 - 18, x - 1, y0 - 14, x - 1, y0);
        Ell(c, x + 3, ya, 1.6, 1.6, "#ff6a6a");
    }

    private void Plaza(Lienzo c)
    {
        double x = _vx;
        Ell(c, x, 512, 132, 24, "#4b3a58");
        Ell(c, x, 511, 126, 21, "#8b6a70");
        Ell(c, x, 510, 116, 18, "#23503f");
        Ell(c, x, 509, 70, 11, "#347052");
        Ell(c, x, 508, 34, 5, "#c9a488");
        // canteros con flores y setos
        var r = Rng(77);
        var flor = new[] { "#1b3d31", "#2e6a47", "#47885a", "#c2466e" };
        for (int i = 0; i < 90; i++)
        {
            double a = r() * TAU, k = .55 + r() * .4, rx = 2 + r() * 2.5, ry = 1.5 + r();
            Ell(c, x + Math.Cos(a) * 112 * k, 510 + Math.Sin(a) * 17 * k, rx, ry, flor[(int)(r() * 4)]);
        }
        // reflectores
        foreach (var (dx, dy) in new (double, double)[] { (-58, 516), (-32, 520), (38, 520), (64, 516) })
        {
            Poly(c, Lin(c, 0, dy, 0, 400, (0, "rgba(255,226,170,.34)"), (1, "rgba(255,226,170,0)")),
                x + dx - 2, dy, x + dx + 2, dy, x + dx * .1 + 9, 400, x + dx * .1 - 9, 400);
            Rect(c, x + dx - 3, dy, 6, 3, "#141028"); Ell(c, x + dx, dy - 1, 2.6, 1.6, "#fff4d0");
            Glow(c, x + dx, dy - 1, 14, 9, Rgb(255, 230, 170), .9);
        }
    }

    // ---------------- carteles ----------------
    private void SignBoard(Lienzo c, Cartel s)
    {
        var (x, y, w, h) = (s.X, s.Y, s.W, s.H);
        Glow(c, x + w / 2, y + h / 2, w * .85, h * 1.7, s.Rgb, .36);
        Line(c, "#2b2244", 3, x + w * .2, y, x + w * .2, y - 14); Line(c, "#2b2244", 3, x + w * .8, y, x + w * .8, y - 14);
        if (s.Marq)
        {
            Poly(c, "#3a1830", x - 8, y + h, x + w + 8, y + h, x + w - 10, y + h + 12, x + 10, y + h + 12);
            for (double i = x + 16; i < x + w - 10; i += 22) { Ell(c, i, y + h + 8, 2.4, 1.8, "#fff0c0"); Glow(c, i, y + h + 16, 12, 22, Rgb(255, 200, 110), .4); }
            Rect(c, x - 6, y - 6, w + 12, h + 12, "#6a2448");
            Poly(c, "#6a2448", x + w * .3, y - 6, x + w / 2, y - 24, x + w * .7, y - 6);
            Ell(c, x + w / 2, y - 13, 5, 5, "#ffc247");
        }
        Rect(c, x - 2, y - 2, w + 4, h + 4, Lienzo.Rgba(s.Rgb.R, s.Rgb.G, s.Rgb.B, .9));
        Rect(c, x, y, w, h, "#170c2a");
    }

    private void SignText(Lienzo c, Cartel s)
    {
        var (x, y, w, h) = (s.X, s.Y, s.W, s.H);
        c.textAlign = "center"; c.textBaseline = "middle"; c.lineJoin = "round";
        c.font = FormattableString.Invariant($"{s.Size}px {s.Font}, Righteous, sans-serif");
        Glow(c, x + w / 2, y + h / 2, w * .58, h * .75, s.Rgb, .3);
        c.lineWidth = 3.5; c.strokeStyle = Lienzo.Rgba(s.Rgb.R, s.Rgb.G, s.Rgb.B, .4);
        var lines = s.Text.Split('|');
        for (int i = 0; i < lines.Length; i++)
        {
            double yy = y + h * (i + .5) / lines.Length + 1;
            c.strokeText(lines[i], x + w / 2, yy, w - 12);
            c.fillStyle = s.Ink; c.fillText(lines[i], x + w / 2, yy, w - 12);
        }
    }

    // ---------------- árboles ----------------
    private void PaloBorracho(Lienzo c, double x, double y, double s, int seed)
    {
        c.save(); c.translate(x, y); c.scale(s, s);
        Ell(c, 0, 0, 62, 9, "rgba(5,4,16,.5)");
        c.beginPath(); c.moveTo(-13, 0); c.bezierCurveTo(-36, -30, -24, -66, -9, -100); c.lineTo(-6, -135); c.lineTo(6, -135); c.lineTo(9, -100);
        c.bezierCurveTo(24, -66, 36, -30, 13, 0); c.closePath();
        c.fillStyle = Lin(c, -28, 0, 28, 0, (0, "#a8785c"), (.35, "#6c5450"), (1, "#261c34")); c.fill();
        for (int i = 0; i < 9; i++)
        {
            double px = -18 + i * 13 % 32, py = -14 - i * 23 % 62;
            Poly(c, "#3a2a3a", px - 2.5, py, px, py - 6, px + 2.5, py);
        }
        Line(c, "#4a3848", 7, 0, -115, -34, -158); Line(c, "#3a2c40", 7, 0, -110, 36, -152); Line(c, "#4a3848", 6, 0, -125, 4, -176);
        var r = Rng(seed);
        var tufts = new (double A, double B, double R)[] { (-46, -158, 30), (46, -152, 30), (-20, -184, 34), (26, -186, 32), (2, -160, 32), (-60, -140, 20), (62, -136, 19) };
        foreach (var (a, b, rr) in tufts) Ell(c, a, b, rr, rr * .72, "#173029");
        foreach (var (a, b, rr) in tufts) Ell(c, a - 4, b - 6, rr * .74, rr * .48, "#2a4f3c");
        var flor = new[] { "#ff8fb4", "#e85f94", "#ffc0d4", "#4f7d52" };
        for (int i = 0; i < 100; i++)
        {
            var (a, b, rr) = tufts[i % tufts.Length];
            double fx = a + (r() - .5) * rr * 1.7, fy = b + (r() - .7) * rr;
            Ell(c, fx, fy, 4, 3.4, flor[(int)(r() * 4)]);
        }
        c.restore();
    }

    // ---------------- primitivas ----------------
    private static void Poly(Lienzo c, Estilo fill, params double[] p)
    {
        c.beginPath(); c.moveTo(p[0], p[1]);
        for (int i = 2; i < p.Length; i += 2) c.lineTo(p[i], p[i + 1]);
        c.closePath(); c.fillStyle = fill; c.fill();
    }

    private static void Line(Lienzo c, Estilo color, double lw, params double[] p)
    {
        c.beginPath(); c.moveTo(p[0], p[1]);
        for (int i = 2; i < p.Length; i += 2) c.lineTo(p[i], p[i + 1]);
        c.strokeStyle = color; c.lineWidth = lw; c.stroke();
    }

    private static void Ell(Lienzo c, double x, double y, double rx, double ry, Estilo fill)
    {
        c.beginPath(); c.ellipse(x, y, Math.Max(.1, rx), Math.Max(.1, ry), 0, 0, TAU); c.fillStyle = fill; c.fill();
    }

    private static void Rect(Lienzo c, double x, double y, double w, double h, Estilo fill)
    {
        c.fillStyle = fill; c.fillRect(x, y, w, h);
    }

    private static Degradado Lin(Lienzo c, double x0, double y0, double x1, double y1, params (double O, string C)[] stops)
    {
        var g = c.createLinearGradient(x0, y0, x1, y1);
        foreach (var (o, col) in stops) g.addColorStop(o, col);
        return g;
    }

    // Halos: un degradado radial de radio 1 por color, reutilizado con escala.
    private void Glow(Lienzo c, double x, double y, double rx, double ry, Color rgb, double a)
    {
        if (!_halos.TryGetValue(rgb, out var g))
        {
            g = c.createRadialGradient(0, 0, 0, 0, 0, 1);
            g.addColorStop(0, rgb);
            g.addColorStop(.4, Lienzo.Rgba(rgb.R, rgb.G, rgb.B, .42));
            g.addColorStop(1, Lienzo.Rgba(rgb.R, rgb.G, rgb.B, 0));
            _halos[rgb] = g;
        }
        double prev = c.globalAlpha;
        c.save(); c.translate(x, y); c.scale(rx, ry); c.globalAlpha = prev * a;
        c.fillStyle = g; c.fillRect(-1, -1, 2, 2); c.restore();
    }

    // ---------------- trazados guardados ----------------
    /// <summary>Agrega un polígono cerrado.</summary>
    private static Trazado Figura(Trazado t, params double[] p) { Linea(t, p); t.closePath(); return t; }

    private static Trazado Linea(Trazado t, params double[] p)
    {
        t.moveTo(p[0], p[1]);
        for (int i = 2; i < p.Length; i += 2) t.lineTo(p[i], p[i + 1]);
        return t;
    }

    private static Trazado Disco(Trazado t, double x, double y, double rx, double ry)
    {
        t.moveTo(x + rx, y); t.ellipse(x, y, rx, ry, 0, 0, TAU); t.closePath();
        return t;
    }

    private static Trazado Forma(Point[] p) => Figura(new Trazado(), p[0].X, p[0].Y, p[1].X, p[1].Y, p[2].X, p[2].Y, p[3].X, p[3].Y);
    private static Trazado Poligono(params double[] p) => Figura(new Trazado(), p);
    private static Trazado Quebrada(params double[] p) => Linea(new Trazado(), p);
    private static Trazado Elipse(double x, double y, double rx, double ry) => Disco(new Trazado(), x, y, rx, ry);
}
