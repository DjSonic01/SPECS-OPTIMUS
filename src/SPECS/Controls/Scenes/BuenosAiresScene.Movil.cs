using System.Windows.Media;

namespace Specs.Controls;

/// <summary>Capa móvil de «Buenos Aires de Noche»: nada de texto, y las formas fijas se arman una sola vez.</summary>
internal sealed partial class BuenosAiresScene
{
    // Obelisco (se arma en PrepararMovil porque depende del punto de fuga)
    private Trazado _obContorno = new(), _obSombra = new(), _obArista = new(), _obArista2 = new();
    // bombitas de la marquesina: una forma por cada una de las 4 fases
    private readonly Trazado[] _bombitas = { new(), new(), new(), new() };

    private void PrepararMovil()
    {
        double x = _vx, top = ObBase - ObH;
        _obContorno = Poligono(x - 21, ObBase, x + 24, ObBase, x + 17, top + ObTip, x + 3, top, x - 13, top + ObTip);
        _obSombra = Poligono(x + 11, ObBase, x + 30, ObBase, x + 30, top, x + 3, top, x + 8, top + ObTip);
        _obArista = Quebrada(x - 21, ObBase, x - 13, top + ObTip, x + 3, top);
        _obArista2 = Quebrada(x + 11, ObBase, x + 8, top + ObTip, x + 3, top);
        _mesas = ArmarMesas();

        foreach (var t in _bombitas) t.Clear();
        foreach (var s in _carteles)
        {
            if (!s.Marq) continue;
            var (bx, y, w, h) = (s.X, s.Y, s.W, s.H);
            double per = 2 * (w + h), n = Math.Floor(per / 13 + .5);
            for (int i = 0; i < n; i++)
            {
                double p = i * per / n, px, py;
                if (p < w) { px = bx + p; py = y - 3; }
                else if ((p -= w) < h) { px = bx + w + 3; py = y + p; }
                else if ((p -= h) < w) { px = bx + w - p; py = y + h + 3; }
                else { px = bx - 3; py = y + h - (p - w); }
                for (int fase = 0; fase < 4; fase++)
                    if ((i + fase) % 4 < 2) Disco(_bombitas[fase], px, py, 2.3, 2.3);
            }
        }
    }

    public void Draw(Lienzo c, double w, double h, double t)
    {
        c.save(); c.scale(_k, _k); c.lineCap = "butt"; c.lineJoin = "round";
        Estrellas(c, t);
        Avion(c, t);
        Ventanas(c, t);
        int fase = (int)Mod(Math.Floor(t * 5), 4);
        c.fillStyle = "#fff6d2"; c.fill(_bombitas[fase]);
        c.fillStyle = "#a8703a"; c.fill(_bombitas[(fase + 2) % 4]);
        Autos(c, t);
        Destellos(c, t);
        // colectivo
        double u = Mod(t + 3, 26) / 11;
        if (u < 1) Bus(c, -180 + u * (_w + 360), 668 + Math.Sin(t * 11) * .5, t);
        Evento(c, t);
        // primer plano (los peatones van más atrás que el farol y las mesas)
        foreach (var p in _peatones) Walker(c, p, t);
        Lamp(c, _tango - 92, 735, .93, false);
        Mesas(c, t);
        Tango(c, _tango, 744, t);
        c.restore();
    }

    // estrellas que titilan
    private void Estrellas(Lienzo c, double t)
    {
        foreach (var s in _estrellas)
        {
            double a = Math.Sin(t * s.F + s.P);
            c.globalAlpha = .35 + .45 * a * a;
            Ell(c, s.X, s.Y, 1.3, 1.3, "#eef2ff");
        }
        c.globalAlpha = 1;
    }

    private static readonly Trazado AvionEstela = Quebrada(-70, 6, -8, .7), AvionCuerpo = Elipse(0, 0, 8, 1.8),
        AvionAlas = Figura(Figura(new Trazado(), -2, 0, -8, 7, 3, 0), -7, 0, -10, -6, -4, 0), AvionLuz = Elipse(-5, 4, 1.5, 1.5);

    private void Avion(Lienzo c, double t)
    {
        double u = Mod(t + 6, 48) / 30;
        if (u >= 1) return;
        double x = -40 + u * (_w + 80), y = 150 - u * 80;
        c.save(); c.translate(x, y);
        c.strokeStyle = "rgba(200,200,240,.14)"; c.lineWidth = 2; c.stroke(AvionEstela);
        c.fillStyle = "#8d86b8"; c.fill(AvionCuerpo);
        c.fillStyle = "#6e689a"; c.fill(AvionAlas);
        bool on = Mod(t, 1.2) < .18;
        Glow(c, 6, 1, 9, 9, on ? Rgb(255, 255, 255) : Rgb(255, 70, 90), on ? 1 : .8);
        c.fillStyle = "#5ad1ff"; c.fill(AvionLuz);
        c.restore();
    }

    // ventanas que se apagan y luz de televisor, que cambia despacio
    private void Ventanas(Lienzo c, double t)
    {
        c.fillStyle = "#161230";
        foreach (var b in _parpadeos)
            if (Mod(t + b.Ph, b.Per) < b.Per * .35) c.fill(b.Forma);
        foreach (var v in _teles)
        {
            double a = .5 + .5 * Math.Sin(t * 1.3 + v.Ph) * Math.Sin(t * .47 + v.Ph * 2);
            c.fillStyle = "#1c3a6e"; c.fill(v.Forma);
            c.globalAlpha = .25 + .55 * a; c.fillStyle = "#7fd4ff"; c.fill(v.Forma); c.globalAlpha = 1;
            c.fillStyle = "#10122a"; c.fill(v.Silueta);
        }
    }

    // ---------------- vehículos ----------------
    // del más lejano al más cercano; se apagan entre la senda peatonal y el cordón
    private void Autos(Lienzo c, double t)
    {
        for (int i = 0; i < _autos.Length; i++)
        {
            var k = _autos[i];
            double u = Mod(t / k.Dur + k.Ph, 1);
            _ordenD[i] = k.Front ? 34 * Math.Pow(6, u) : 204 * Math.Pow(1.0 / 6, u);
            _orden[i] = k;
        }
        Array.Sort(_ordenD, _orden);
        for (int i = 0; i < _orden.Length; i++)
        {
            double d = _ordenD[i];
            double a = Clamp((d - 34) / 18, 0, 1) * Clamp((198 - d) / 36, 0, 1);
            if (a <= 0) continue;
            c.globalAlpha = a;
            Car(c, Gx(_orden[i].Off, d), HZ + d, d / D * .9, _orden[i]);
        }
        c.globalAlpha = 1;
    }

    private static readonly Trazado AutoSombra = Elipse(0, 4, 94, 13), AutoCuerpo = ArmarCuerpo(),
        AutoTecho = Poligono(-62, -48, -44, -86, 44, -86, 62, -48), AutoVidrio = Poligono(-53, -51, -39, -80, 39, -80, 53, -51),
        AutoBrillo = Poligono(-30, -52, -18, -79, -4, -79, -20, -52), AutoCartel = Poligono(-46, -83, -40, -92, 40, -92, 46, -83),
        AutoCintura = Quebrada(-70, -49, 70, -49), AutoParrilla = Linea(Quebrada(-30, -24, 30, -24), -30, -18, 30, -18),
        AutoRuedas = Figura(Figura(new Trazado(), -74, -16, -50, -16, -50, 6, -74, 6), 50, -16, 74, -16, 74, 6, 50, 6),
        AutoFaros = Disco(Elipse(-58, -30, 12, 7), 58, -30, 12, 7);

    // estela según cuántas filas entran; el degradado reproduce el desvanecido de cada fila
    private static readonly Trazado[] Estelas = Enumerable.Range(0, 11).Select(ArmarEstela).ToArray();
    private static readonly Degradado EstelaBlanca = Desvanecido(255, 244, 214), EstelaRoja = Desvanecido(255, 50, 70);

    private static Trazado ArmarEstela(int filas)
    {
        var t = new Trazado();
        for (int n = 0; n < filas; n++)
        {
            double y = 12 + n * 11, w = n % 2 == 1 ? 14 : 22;
            foreach (int dx in new[] { -48, 48 }) Figura(t, dx - w / 2, y, dx + w / 2, y, dx + w / 2, y + 4, dx - w / 2, y + 4);
        }
        return t;
    }

    private static Degradado Desvanecido(byte r, byte g, byte b)
    {
        var d = new Degradado(0, 0, 0, 125);
        d.addColorStop(0, Lienzo.Rgba(r, g, b, .42)); d.addColorStop(1, Lienzo.Rgba(r, g, b, 0));
        return d;
    }

    private static Trazado ArmarCuerpo()
    {
        var t = new Trazado();
        t.moveTo(-82, -8); t.quadraticCurveTo(-86, -44, -64, -50); t.lineTo(64, -50); t.quadraticCurveTo(86, -44, 82, -8);
        t.quadraticCurveTo(0, 2, -82, -8);
        return t;
    }

    private void Car(Lienzo c, double x, double y, double s, Auto k)
    {
        c.save(); c.translate(x, y); c.scale(s, s);
        var rgb = k.Front ? Rgb(255, 244, 214) : Rgb(255, 50, 70);
        // reflejo en el asfalto: trazos cortos que nunca pasan del cordón
        double end = Math.Min(120, (690 - y) / s);
        int filas = end > 12 ? (int)Math.Ceiling((end - 12) / 11) : 0;
        if (filas > 0) { c.fillStyle = k.Front ? EstelaBlanca : EstelaRoja; c.fill(Estelas[Math.Min(filas, Estelas.Length - 1)]); }
        if (s > .2)
        {
            c.fillStyle = "rgba(4,3,14,.65)"; c.fill(AutoSombra);
            c.fillStyle = "#06050f"; c.fill(AutoRuedas);
            string col = k.Taxi ? "#15131c" : k.Col;
            c.fillStyle = col; c.fill(AutoCuerpo); c.fill(AutoTecho);
            c.fillStyle = k.Front ? "#56618c" : "#2c2c52"; c.fill(AutoVidrio);
            c.fillStyle = "rgba(255,220,190,.18)"; c.fill(AutoBrillo);
            if (k.Taxi)
            {
                c.fillStyle = "#ffc92e"; c.fill(AutoCartel);
                Rect(c, -13, -101, 26, 10, "#fff0b0");
            }
            c.strokeStyle = "rgba(255,200,170,.55)"; c.lineWidth = 2; c.stroke(AutoCintura);
            Rect(c, -18, -26, 36, 11, k.Front ? "#3c3654" : "#cfd3e0");
            if (k.Front) { c.strokeStyle = "#565070"; c.stroke(AutoParrilla); }
        }
        Glow(c, -58, -30, 34, 28, rgb, .85);
        Glow(c, 58, -30, 34, 28, rgb, .85);
        c.fillStyle = k.Front ? "#fffdf0" : "#ff3048"; c.fill(AutoFaros);
        c.restore();
    }

    // colectivo: las piezas del mismo color van juntas en un solo trazado
    private static readonly Trazado BusSombra = Elipse(0, 2, 160, 10), BusCaja = ArmarCaja(),
        BusParabrisas = Poligono(108, -86, 137, -86, 144, -52, 108, -52), BusReflejo = Poligono(112, -86, 120, -86, 132, -52, 122, -52),
        BusFilete1 = Volutas(1), BusFilete2 = Volutas(0), BusRayas = Linea(Quebrada(-146, -49, 151, -49), -146, -25, 151, -25),
        BusZocalo = Quebrada(-146, -18, 150, -18), BusRayos = Linea(Quebrada(-9, 0, 9, 0), 0, -9, 0, 9),
        BusBotones = Botones(3, 0), BusBrillos = Botones(1, -1), BusLetrero = Letrero(),
        BusMarcos = Ventanillas(0, 35, 32), BusLuces = Ventanillas(2, 31, 28), BusPasajeros = Pasajeros(),
        BusCubiertas = Disco(Elipse(-98, -9, 19, 19), 100, -9, 19, 19), BusLlantas = Disco(Elipse(-98, -9, 9, 9), 100, -9, 9, 9),
        BusEjes = Disco(Elipse(-98, -9, 3, 3), 100, -9, 3, 3);
    private static readonly Degradado BusRojo = Vertical(-101, -8, "#e4475b", "#b8283f", "#6d1630", .55);

    private static Degradado Vertical(double y0, double y1, string a, string b, string z, double medio)
    {
        var g = new Degradado(0, y0, 0, y1);
        g.addColorStop(0, a); g.addColorStop(medio, b); g.addColorStop(1, z);
        return g;
    }

    private static Trazado ArmarCaja()   // carrocería (avanza hacia la derecha)
    {
        var t = new Trazado();
        t.moveTo(-146, -10); t.lineTo(-146, -86); t.quadraticCurveTo(-144, -100, -128, -101);
        t.lineTo(122, -101); t.quadraticCurveTo(142, -99, 146, -78); t.lineTo(152, -40); t.lineTo(150, -10); t.closePath();
        return t;
    }

    private static Trazado Volutas(int paridad)   // volutas de filete de un color
    {
        var t = new Trazado();
        for (int i = -3; i <= 3; i++)
        {
            if ((i & 1) != paridad) continue;
            Voluta(t, i * 38 + 3, -37, 1, 1); Voluta(t, i * 38 - 3, -37, -1, -1);
        }
        return t;
    }

    private static void Voluta(Trazado t, double x, double y, double s, double dir)
    {
        t.moveTo(x, y);
        t.bezierCurveTo(x + 8 * s, y - 9 * dir, x + 20 * s, y - 5 * dir, x + 18 * s, y + 2 * dir);
        t.bezierCurveTo(x + 16 * s, y + 7 * dir, x + 9 * s, y + 4 * dir, x + 11 * s, y);
        t.moveTo(x + 6 * s, y - 2 * dir); t.quadraticCurveTo(x + 10 * s, y - 11 * dir, x + 24 * s, y - 7 * dir);
    }

    private static Trazado Botones(double radio, double corrido)
    {
        var t = new Trazado();
        for (int i = -3; i <= 3; i++) Disco(t, i * 38 + corrido, -37 + corrido, radio, radio);
        return t;
    }

    private static Trazado Ventanillas(double margen, double w, double h)
    {
        var t = new Trazado();
        for (int i = 0; i < 6; i++) { double x = -136 + i * 40 + margen, y = -86 + margen; Figura(t, x, y, x + w, y, x + w, y + h, x, y + h); }
        return t;
    }

    private static Trazado Pasajeros()
    {
        var t = new Trazado();
        for (int i = 0; i < 6; i++)
        {
            if (i == 2) continue;
            double x = -136 + i * 40 + i % 3 * 4;
            Disco(t, x + 12, -69, 5.5, 6.5); Disco(t, x + 13, -58, 10, 6);
        }
        return t;
    }

    // «AL CENTRO» dibujado a trazos (evita pintar texto en cada cuadro)
    private static Trazado Letrero()
    {
        var t = new Trazado();
        double x = -23.5;
        void L(params double[] p)   // p en una caja de 4 × 5,4
        {
            var q = new double[p.Length];
            for (int i = 0; i < p.Length; i += 2) { q[i] = x + p[i]; q[i + 1] = -95.6 + p[i + 1]; }
            Linea(t, q);
        }
        foreach (char ch in "AL CENTRO")
        {
            switch (ch)
            {
                case 'A': L(0, 5.4, 0, 1.4, 1.2, 0, 2.8, 0, 4, 1.4, 4, 5.4); L(0, 3.3, 4, 3.3); break;
                case 'L': L(0, 0, 0, 5.4, 3.4, 5.4); break;
                case 'C': L(4, .5, 3, 0, 1.4, 0, 0, 1.4, 0, 4, 1.4, 5.4, 3, 5.4, 4, 4.9); break;
                case 'E': L(3.8, 0, 0, 0, 0, 5.4, 3.8, 5.4); L(0, 2.7, 3, 2.7); break;
                case 'N': L(0, 5.4, 0, 0, 4, 5.4, 4, 0); break;
                case 'T': L(0, 0, 4, 0); L(2, 0, 2, 5.4); break;
                case 'R': L(0, 5.4, 0, 0, 3, 0, 4, 1.2, 3, 2.8, 0, 2.8); L(2.2, 2.8, 4, 5.4); break;
                case 'O': L(1.3, 0, 2.7, 0, 4, 1.4, 4, 4, 2.7, 5.4, 1.3, 5.4, 0, 4, 0, 1.4, 1.3, 0); break;
                default: x -= 2.6; break;
            }
            x += 5.4;
        }
        return t;
    }

    private void Bus(Lienzo c, double x, double y, double t)
    {
        c.save(); c.translate(x, y);
        var charco = Rgb(255, 190, 110);
        Glow(c, -110, 24, 34, 40, charco, .3); Glow(c, -20, 24, 34, 40, charco, .3); Glow(c, 80, 24, 34, 40, charco, .3);
        c.fillStyle = "rgba(4,3,14,.6)"; c.fill(BusSombra);
        c.fillStyle = BusRojo; c.fill(BusCaja);
        Rect(c, -142, -98, 272, 10, "#f3ead8");
        Rect(c, -40, -97, 80, 8, "#1a1020");
        c.strokeStyle = "#ffc247"; c.lineWidth = 1.1; c.stroke(BusLetrero);
        c.fillStyle = "#2a1530"; c.fill(BusMarcos);
        c.fillStyle = "#ffdc92"; c.fill(BusLuces);
        c.fillStyle = "#6b3a3a"; c.fill(BusPasajeros);
        c.fillStyle = "#bfe6f2"; c.fill(BusParabrisas);
        c.fillStyle = "rgba(255,255,255,.45)"; c.fill(BusReflejo);
        // guarda de filete
        Rect(c, -146, -50, 297, 26, "#14324a");
        c.strokeStyle = "#ffc247"; c.lineWidth = 2; c.stroke(BusRayas);
        c.lineWidth = 1.7; c.lineCap = "round";
        c.strokeStyle = "#7fe0c8"; c.stroke(BusFilete1);
        c.strokeStyle = "#ffd36a"; c.stroke(BusFilete2);
        c.fillStyle = "#ff6a7e"; c.fill(BusBotones);
        c.fillStyle = "#fff"; c.fill(BusBrillos);
        c.strokeStyle = "#f3ead8"; c.lineWidth = 2; c.stroke(BusZocalo);
        c.fillStyle = "#0a0814"; c.fill(BusCubiertas);
        c.fillStyle = "#8d88a8"; c.fill(BusLlantas);
        c.fillStyle = "#2a2540"; c.fill(BusEjes);
        c.strokeStyle = "#4a4468";
        for (int i = 0; i < 2; i++)
        {
            c.save(); c.translate(i == 0 ? -98 : 100, -9); c.rotate(t * 7); c.stroke(BusRayos); c.restore();
        }
        Glow(c, 154, -26, 40, 24, Rgb(255, 244, 214), .9); Ell(c, 148, -26, 4, 6, "#fffdf0");
        Glow(c, -148, -28, 22, 18, Rgb(255, 50, 70), .9); Rect(c, -148, -34, 4, 12, "#ff3048");
        c.restore();
    }

    // ---------------- reflejos vivos y evento ----------------
    private void Destellos(Lienzo c, double t)
    {
        // destellos que tiemblan en el asfalto
        foreach (var g in _destellos)
        {
            double a = Math.Sin(t * g.F + g.P);
            c.globalAlpha = .1 + .22 * a * a;
            Rect(c, Gx(g.Off, g.D) + Math.Sin(t * 1.7 + g.P) * 4 - g.W / 2, HZ + g.D, g.W, 1.6, g.Col);
        }
        // reflejo del Obelisco que ondula
        for (int i = 0; i < 16; i++)
        {
            double y = 528 + i * 11, ww = 30 - i * .9 + Math.Sin(t * 2.3 + i * 1.7) * 9;
            c.globalAlpha = .34 - i * .018;
            Rect(c, _vx - ww / 2 + Math.Sin(t * 1.4 + i) * 4, y, ww, 2, "#ffe7bd");
        }
        c.globalAlpha = 1;
    }

    // el Obelisco se viste de celeste y blanco
    private void Evento(Lienzo c, double t)
    {
        if (t < EV) return;
        double e = Mod(t - EV, EV);
        if (e >= EVDUR) return;
        double a = Smooth(e / 2) * Smooth((EVDUR - e) / 2);
        double x = _vx, top = ObBase - ObH, b1 = top + ObH / 3, b2 = top + ObH * 2 / 3;
        c.globalAlpha = a;
        Glow(c, x, ObBase - 170, 150, 250, Rgb(110, 205, 255), .42);
        c.save(); c.clip(_obContorno);
        Rect(c, x - 30, top, 60, ObH / 3, "#63c4f5");
        Rect(c, x - 30, b1, 60, ObH / 3, "#fbfdff");
        Rect(c, x - 30, b2, 60, ObH / 3 + 2, "#63c4f5");
        c.fillStyle = "rgba(18,30,80,.42)"; c.fill(_obSombra);
        c.strokeStyle = "#ffffff"; c.lineWidth = 1.5; c.stroke(_obArista);
        c.strokeStyle = "rgba(255,255,255,.55)"; c.lineWidth = 1; c.stroke(_obArista2);
        Rect(c, x - 5, top + ObTip + 9, 5, 7, "#2c3a66");
        c.restore();
        Ell(c, x + 3, top, 1.6, 1.6, "#ff6a6a");
        Glow(c, x, ObBase - ObH / 2, 55, 110, Rgb(255, 255, 255), .18);
        Glow(c, x, 520, 190, 34, Rgb(110, 205, 255), .55);
        for (int i = 0; i < 18; i++) Rect(c, x - 16 + Math.Sin(t * 2 + i) * 5, 529 + i * 9.5, 32 - i, 2.2, i % 3 != 0 ? "#79ceff" : "#f4fbff");
        c.globalAlpha = 1;
    }

    // ---------------- mobiliario de la avenida ----------------
    private void LampGlow(Lienzo c, double x, double y, double s)
    {
        Glow(c, x, y + 8 * s, 110 * s, 20 * s, Rgb(255, 196, 110), .3);
        foreach (int k in new[] { -1, 1 }) Glow(c, x + k * 50 * s, y - 204 * s, 46 * s, 42 * s, Rgb(255, 206, 130), .75);
    }

    private static readonly Trazado FarolPoste = Poligono(-7, 0, 7, 0, 2.5, -205, -2.5, -205), FarolBrillo = Quebrada(-2, -8, -1, -200),
        FarolPie = Poligono(-10, -12, 10, -12, 10, 0, -10, 0), FarolBrazos = Brazos(),
        FarolPantallas = Figura(Figura(new Trazado(), -38, -212, -62, -212, -55, -200, -45, -200), 38, -212, 62, -212, 55, -200, 45, -200),
        FarolLuces = Disco(Elipse(-50, -200, 8, 5), 50, -200, 8, 5), FarolRemate = Elipse(0, -208, 4, 6);

    private static Trazado Brazos()
    {
        var t = new Trazado();
        foreach (int k in new[] { -1, 1 }) { t.moveTo(0, -186); t.quadraticCurveTo(k * 8, -224, k * 48, -212); }
        return t;
    }

    private void Lamp(Lienzo c, double x, double y, double s, bool halo)   // farol de doble brazo
    {
        if (halo) LampGlow(c, x, y, s);
        c.save(); c.translate(x, y); c.scale(s, s);
        c.fillStyle = "#1a1430"; c.fill(FarolPoste);
        c.strokeStyle = "rgba(255,200,130,.5)"; c.lineWidth = 2; c.stroke(FarolBrillo);
        c.fill(FarolPie);
        c.strokeStyle = "#2d2448"; c.lineWidth = 5; c.stroke(FarolBrazos);
        c.fillStyle = "#2d2448"; c.fill(FarolPantallas);
        c.fillStyle = "#fff3cf"; c.fill(FarolLuces);
        c.fillStyle = "#2d2448"; c.fill(FarolRemate);
        c.restore();
    }

    // ---------------- gente ----------------
    private static readonly Trazado PeatonSombra = Elipse(0, 1, 22, 4), PeatonTapado = Torso(true), PeatonTorso = Torso(false),
        TapadoLuz = Quebrada(10, -90, 9, -66, 14, -34), TorsoLuz = Quebrada(10, -90, 9, -66, 8, -51),
        PeatonCabeza = Elipse(2, -104, 7.5, 9), PeatonMelena = Melena(), PeatonGorra = Elipse(1, -111, 9, 4.5), PeatonPerfil = Arco(2, -104, 7.5, 9, -1.2, .9);

    private static Trazado Torso(bool tapado)
    {
        var t = new Trazado();
        t.moveTo(-8, -92); t.quadraticCurveTo(2, -100, 10, -90); t.lineTo(9, -66);
        t.lineTo(tapado ? 14 : 8, tapado ? -34 : -51); t.lineTo(tapado ? -13 : -8, tapado ? -36 : -51); t.closePath();
        return t;
    }

    private static Trazado Melena()
    {
        var t = new Trazado();
        t.moveTo(3, -114); t.bezierCurveTo(-14, -115, -8, -95, -14, -89); t.lineTo(-2, -94); t.quadraticCurveTo(-3, -106, 9, -110);
        return t;
    }

    private static Trazado Arco(double x, double y, double rx, double ry, double a, double b)
    {
        var t = new Trazado();
        t.ellipse(x, y, rx, ry, 0, a, b);
        return t;
    }

    private static void Limb(Lienzo c, double lw, string col, double x0, double y0, double x1, double y1, double x2, double y2)
    {
        c.beginPath(); c.moveTo(x0, y0); c.lineTo(x1, y1); c.lineTo(x2, y2);
        c.strokeStyle = col; c.lineWidth = lw; c.stroke();
    }

    // muslos (gruesos) y pantorrillas, pies y brazo (finos) se juntan para pintar menos veces
    private readonly Trazado _muslos = new(), _finos = new();

    private void Pierna(double a, double bob)
    {
        double sw = Math.Sin(a) * .45, bend = Math.Max(0, Math.Cos(a)) * .75;
        double kx = Math.Sin(sw) * 29, ky = -54 + bob + Math.Cos(sw) * 27;
        double fx = kx + Math.Sin(sw - bend) * 27, fy = Math.Min(-2, ky + Math.Cos(sw - bend) * 27);
        _muslos.moveTo(0, -54 + bob); _muslos.lineTo(kx, ky);
        _finos.moveTo(kx, ky); _finos.lineTo(fx, fy); _finos.lineTo(fx + 6, fy + .5);
    }

    private void Brazo(double a, double bob)
    {
        double s = Math.Sin(a) * .5;
        _finos.moveTo(1, -88 + bob); _finos.lineTo(Math.Sin(s) * 17 + 1, -71 + bob); _finos.lineTo(Math.Sin(s + .25) * 32 + 1, -57 + bob);
    }

    private void Miembros(Lienzo c, string color)
    {
        c.strokeStyle = color;
        c.lineWidth = 8.5; c.stroke(_muslos);
        c.lineWidth = 6; c.stroke(_finos);
        _muslos.Clear(); _finos.Clear();
    }

    private void Walker(Lienzo c, Peaton p, double t)
    {
        double x = Mod(p.X0 + p.V * t + 60, _w + 120) - 60, dir = p.V > 0 ? 1 : -1;
        double ph = t * Math.Abs(p.V) * .11 + p.Ph;
        c.save(); c.translate(x, p.Y); c.scale(dir * p.S, p.S);
        c.fillStyle = "rgba(3,2,12,.55)"; c.fill(PeatonSombra);
        c.lineCap = "round";
        double bob = -Math.Abs(Math.Cos(ph)) * 2.5;
        Pierna(ph + Math.PI, bob); Brazo(ph, bob); Miembros(c, "#100c22");
        Pierna(ph, bob); Miembros(c, "#1b1532");
        c.save(); c.translate(0, bob);
        c.fillStyle = p.Col; c.fill(p.Coat ? PeatonTapado : PeatonTorso);
        c.strokeStyle = "rgba(255,176,110,.65)"; c.lineWidth = 1.6; c.stroke(p.Coat ? TapadoLuz : TorsoLuz);
        c.restore();
        Brazo(ph + Math.PI, bob); Miembros(c, "#241b3c");
        c.translate(0, bob);
        c.fillStyle = "#1b1532"; c.fill(PeatonCabeza);
        if (p.Hair) { c.fillStyle = "#100a1c"; c.fill(PeatonMelena); }
        else { c.fillStyle = "#100c22"; c.fill(PeatonGorra); }
        c.strokeStyle = "rgba(255,184,120,.6)"; c.lineWidth = 1.4; c.stroke(PeatonPerfil);
        c.restore();
    }

    // Las dos mesas se arman juntas: cada pieza fija es un trazado por color; solo cabezas, un brazo y la vela se mueven.
    private (Trazado T, string Color, double Ancho)[][] _mesas = Array.Empty<(Trazado, string, double)[]>();
    private static readonly Trazado SentadoCabeza = Elipse(3, -80, 7.5, 9), SentadoPelo = Elipse(0, -84, 8.5, 6), SentadoPerfil = Arco(3, -80, 7.5, 9, -1, 1);

    private (double X, double Y, int Seed)[] Lugares => new[] { (_cafe, 740.0, 1), (_cafe2, 746.0, 4) };

    // Ancho 0 = relleno; si no, trazo. [0] va detrás de las cabezas, [1] delante y [2] sobre las velas.
    private (Trazado, string, double)[][] ArmarMesas()
    {
        Trazado sombra = new(), sillas = new(), piernas = new(), torsoIzq = new(), torsoDer = new(), brazos = new(), luces = new(),
            pies = new(), bases = new(), cantos = new(), tapas = new(), velas = new(), agua = new(), vino = new();
        static void Caja(Trazado t, double x, double y, double w, double h) => Figura(t, x, y, x + w, y, x + w, y + h, x, y + h);
        foreach (var (x, y, _) in Lugares)
        {
            Disco(sombra, x, y + 1, 62, 6);
            foreach (int k in new[] { -1, 1 })
            {
                double X(double px) => x + k * (px - 44);   // la persona mira hacia la mesa
                Linea(sillas, X(-13), y - 66, X(-10), y - 30, X(10), y - 30); Linea(sillas, X(-10), y - 30, X(-13), y);
                Linea(sillas, X(8), y - 30, X(12), y);
                Linea(piernas, X(-1), y - 34, X(19), y - 35, X(20), y - 4, X(26), y - 3);
                var torso = k < 0 ? torsoIzq : torsoDer;
                torso.moveTo(X(-9), y - 34); torso.quadraticCurveTo(X(-11), y - 66, X(1), y - 71);
                torso.quadraticCurveTo(X(12), y - 68, X(8), y - 34); torso.closePath();
                if (k < 0) Linea(brazos, X(2), y - 62, X(10), y - 47, X(25), y - 52);
                Linea(luces, X(6), y - 68, X(9), y - 52);
            }
            Linea(pies, x, y - 44, x, y - 3); Linea(bases, x - 11, y - 1, x + 11, y - 1);
            Disco(cantos, x, y - 45, 23, 4.5); Disco(tapas, x, y - 46, 21, 3.2);
            Caja(velas, x - 2, y - 55, 4, 8);
            Caja(agua, x - 13, y - 53, 4, 7); Caja(vino, x + 9, y - 53, 4, 7);
        }
        return new[]
        {
            new[] { (sombra, "rgba(3,2,12,.55)", 0.0), (sillas, "#8b6470", 3.0), (piernas, "#150f28", 8.0), (torsoIzq, "#4a1f3e", 0.0), (torsoDer, "#1d2a4a", 0.0), (brazos, "#2a1f3e", 5.5) },
            new[] { (luces, "rgba(255,190,120,.55)", 1.5), (pies, "#b58a78", 3.5), (bases, "#b58a78", 3.0), (cantos, "#d9b9a4", 0.0), (tapas, "#f2dcc4", 0.0), (velas, "#fff1c8", 0.0) },
            new[] { (agua, "rgba(200,230,255,.75)", 0.0), (vino, "rgba(255,120,120,.75)", 0.0) },
        };
    }

    private void Mesas(Lienzo c, double t)
    {
        c.lineCap = "round";
        Piezas(c, _mesas[0]);
        var lugares = Lugares;
        foreach (var (x, y, seed) in lugares)
            foreach (int k in stackalloc[] { -1, 1 })
            {
                double nod = Math.Sin(t * 1.3 + seed + k * 2) * 1.6;
                c.save(); c.translate(x - 44 * k, y); c.scale(k, 1);
                if (k > 0) Limb(c, 5.5, "#2a1f3e", 2, -62, 10, -47, 25, -52 + nod * 2);
                c.translate(nod * .6, 0);
                c.fillStyle = "#1b1430"; c.fill(SentadoCabeza);
                c.fillStyle = "#100a1e"; c.fill(SentadoPelo);
                c.strokeStyle = "rgba(255,190,120,.75)"; c.lineWidth = 1.4; c.stroke(SentadoPerfil);
                c.restore();
            }
        Piezas(c, _mesas[1]);
        foreach (var (x, y, seed) in lugares) Ell(c, x, y - 58 + Math.Sin(t * 9 + seed) * .5, 1.8, 3.2, "#ffb340");
        Piezas(c, _mesas[2]);
    }

    // ---------------- tango ----------------
    // Toda la pareja es rígida (gira y se balancea entera); solo cambia el vuelo del vestido.
    private static readonly (Trazado T, string Color, double Ancho)[] TangoPiernas = ArmarPiernas();
    private static readonly (Trazado T, string Color, double Ancho)[] TangoArriba = ArmarArriba();
    private static readonly Trazado TangoSombra = Elipse(0, 1, 68, 8);
    private static readonly Degradado Vestido = VestidoRojo();

    private static Degradado VestidoRojo()
    {
        var g = new Degradado(-4, 0, 34, 0);
        g.addColorStop(0, "#8e123e"); g.addColorStop(.5, "#e0245e"); g.addColorStop(1, "#ff5a8c");
        return g;
    }

    private const string Oscuro = "#0f0a1e", Traje = "#1c1636", Piel = "#c98a72";

    // Ancho 0 = relleno; si no, trazo.
    private static (Trazado, string, double)[] ArmarPiernas()
    {
        var torso = new Trazado();
        torso.moveTo(-23, -62); torso.quadraticCurveTo(-27, -96, -15, -109); torso.quadraticCurveTo(-4, -115, 3, -105);
        torso.quadraticCurveTo(0, -84, -6, -62); torso.closePath();
        return new[]
        {
            // él: piernas en paso
            (Quebrada(-17, -64, -28, -35, -36, -4), Oscuro, 9.5), (Quebrada(-36, -3, -27, -2), "#06040e", 5.0),
            (Quebrada(-13, -64, -4, -36, -9, -4), Traje, 10.0), (Quebrada(-9, -3, 1, -2), "#06040e", 5.0),
            // ella: pierna de apoyo y pierna extendida hacia atrás
            (Quebrada(12, -62, 8, -33, 4, -6), Piel, 6.5), (Quebrada(4, -6, 10, -2), "#ffd0d8", 4.0), (Quebrada(4, -5, 2, -1), "#ff3d81", 2.0),
            (Quebrada(16, -62, 40, -37), Piel, 9.0), (Quebrada(40, -37, 66, -5), Piel, 6.0),
            (Quebrada(65, -6, 73, -3), "#ff3d81", 4.5), (Quebrada(65, -6, 63, 0), "#ff3d81", 2.0),
            // torso de él, inclinado hacia ella
            (torso, Traje, 0.0), (Quebrada(-22, -64, -23, -96, -15, -108), "rgba(120,190,255,.6)", 1.6),
        };
    }

    private static (Trazado, string, double)[] ArmarArriba()
    {
        var pelo = new Trazado();
        pelo.ellipse(-10, -125, 9.5, 8, 0, Math.PI * .7, TAU * 1.02);
        var rodete = new Trazado();
        rodete.moveTo(-1, -124); rodete.bezierCurveTo(6, -132, 19, -125, 14, -112); rodete.quadraticCurveTo(12, -107, 8, -108);
        rodete.quadraticCurveTo(12, -119, -1, -124);
        // sombrero inclinado: puntos girados 0,12 rad alrededor de (-10, -129)
        static double[] Gira(params double[] p)
        {
            double cos = Math.Cos(.12), sin = Math.Sin(.12);
            var q = new double[p.Length];
            for (int i = 0; i < p.Length; i += 2) { q[i] = -10 + p[i] * cos - p[i + 1] * sin; q[i + 1] = -129 + p[i] * sin + p[i + 1] * cos; }
            return q;
        }
        var ala = new Trazado();
        ala.ellipse(-10, -129, 15, 3.2, .12, 0, TAU);
        return new[]
        {
            // cabezas, muy juntas
            (Elipse(-9, -122, 8.5, 10), Piel, 0.0), (pelo, Oscuro, 0.0), (ala, "#08050f", 0.0),
            (Poligono(Gira(-8, 0, -7, -9, 0, -7, 7, -9, 8, 0)), "#140d24", 0.0), (Poligono(Gira(-8, -3.5, 8, -3.5, 8, -1, -8, -1)), "#7a2a50", 0.0),
            (Elipse(6, -117, 7.5, 9), Piel, 0.0), (rodete, "#1a0c18", 0.0), (Elipse(16, -115, 5.5, 5.5), "#1a0c18", 0.0), (Elipse(9, -126, 3, 3), "#ff3d81", 0.0),
            // abrazo: brazo de él en su espalda, brazo de ella sobre su hombro, manos en alto
            (Quebrada(-12, -101, 0, -82, 13, -87), Traje, 6.5), (Elipse(14, -87, 3, 2.6), Piel, 0.0),
            (Quebrada(5, -101, -5, -96, -17, -103), Piel, 4.2),
            (Quebrada(-18, -102, -37, -96), Traje, 7.0), (Quebrada(-37, -96, -40, -116), Traje, 5.5),
            (Quebrada(4, -99, -17, -106, -38, -117), Piel, 3.6), (Elipse(-40, -118, 3.6, 4), Piel, 0.0),
        };
    }

    private static void Piezas(Lienzo c, (Trazado T, string Color, double Ancho)[] piezas)
    {
        foreach (var (t, color, ancho) in piezas)
        {
            if (ancho == 0) { c.fillStyle = color; c.fill(t); }
            else { c.strokeStyle = color; c.lineWidth = ancho; c.stroke(t); }
        }
    }

    private void Tango(Lienzo c, double x, double y, double t)
    {
        double turn = Math.Cos(t * .42);
        double sx = (turn >= 0 ? 1 : -1) * Math.Max(.45, Math.Min(1, Math.Abs(turn) * 2.6));
        c.save(); c.translate(x, y);
        c.save(); c.translate(8 * sx, 0); c.fillStyle = "rgba(3,2,12,.6)"; c.fill(TangoSombra); c.restore();
        c.rotate(Math.Sin(t * 1.5) * .025); c.scale(sx * 1.12, 1.12);
        c.lineCap = "round";
        Piezas(c, TangoPiernas);
        // vestido de ella, con tajo y vuelo
        double flare = Math.Sin(t * 3) * 3;
        c.beginPath(); c.moveTo(1, -103); c.quadraticCurveTo(14, -108, 17, -98); c.quadraticCurveTo(13, -82, 20, -66);
        c.quadraticCurveTo(28, -56, 40 + flare, -37); c.quadraticCurveTo(30, -44, 23, -52); c.quadraticCurveTo(18, -40, 13 - flare, -22);
        c.quadraticCurveTo(6, -34, -3, -32); c.quadraticCurveTo(4, -50, 3, -68); c.quadraticCurveTo(-1, -84, 1, -103); c.closePath();
        c.fillStyle = Vestido; c.fill();
        c.beginPath(); c.moveTo(17, -98); c.lineTo(14, -82); c.lineTo(20, -66); c.lineTo(30, -52); c.lineTo(40 + flare, -37);
        c.strokeStyle = "rgba(255,200,170,.8)"; c.lineWidth = 1.4; c.stroke();
        Piezas(c, TangoArriba);
        c.restore();
    }
}
