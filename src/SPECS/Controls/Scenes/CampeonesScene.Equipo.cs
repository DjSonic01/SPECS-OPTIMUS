namespace Specs.Controls;

// La gente: la hinchada del frente y los seis jugadores anónimos.
internal sealed partial class CampeonesScene
{
    // ---------------- hinchada ----------------

    private record struct Brazo(double Hx, double Hy, double Ex, double Ey, double Mx, double My);
    private record struct Lugar(double X, double Y, double K, double Base);

    private const double Tope = 501;              // altura mínima de las manos delante del cartel y del 10
    private Brazo[] _brazos = [];
    private Lugar[] _pos = [];
    private bool[] _bufandas = [];

    private void ArmarHinchada()
    {
        _brazos = new Brazo[_front.Length * 2];
        _pos = new Lugar[_front.Length];
        _bufandas = new bool[_front.Length];
    }

    private void Hinchas(Lienzo c, double t, double E, double W)
    {
        double up = Clamp(E * 1.4);
        for (int i = 0; i < _front.Length; i++)
        {
            var p = _front[i];
            double piso = Piso(p.X, W), salto = Math.Abs(Math.Sin(Math.PI * (t * 1.5 + p.Ph))) * 9 * E;
            double x = p.X, y = piso + p.Dy - salto, k = p.Sz;
            _pos[i] = new Lugar(x, y, k, piso);
            double vaiven = Math.Sin(t * TAU * 63 / P + p.Ph * 7) * 4 * E;
            double alzaMax = p.Tapa ? Clamp((30 - (Tope - y) / k) / 49) : 1;
            bool bufanda = false;
            for (int n = 0; n < 2; n++)
            {
                int d = n == 0 ? -1 : 1;
                double alza = p.Extra > 0 ? (d > 0 ? Math.Max(.75, up) : .15)
                    : p.Pose == 0 || p.Pose == 3 || (p.Pose == 1 && d < 0) || (p.Pose == 2 && d > 0) ? up : .08;
                bufanda = p.Pose == 3 && p.Extra == 0 && alza > .5;
                alza = Math.Min(alza, alzaMax);
                _brazos[i * 2 + n] = new Brazo(
                    x + d * 7 * k, y + 11 * k,
                    x + d * Lerp(12, 15, alza) * k + vaiven * alza * .4, y + Lerp(20, 1, alza) * k,
                    x + d * Lerp(9, p.Pose == 3 ? 11 : 12, alza) * k + vaiven * alza, y + Lerp(30, -19, alza) * k);
            }
            _bufandas[i] = bufanda;
        }

        c.lineCap = "round"; c.lineJoin = "round";
        // Cada pieza se pinta suelta: un trazado con toda la hinchada abarca la pantalla y cuesta el triple.
        // antebrazos y manos
        c.lineWidth = 3.6;
        for (int i = 0; i < _brazos.Length; i++)
        {
            var b = _brazos[i];
            var color = _front[i / 2].Piel switch { 0 => "#b78972", 1 => "#d2a78c", _ => "#94705f" };
            c.strokeStyle = color; c.fillStyle = color;
            c.strokeLine(b.Ex, b.Ey, b.Mx, b.My);
            c.beginPath(); c.arc(b.Mx, b.My, 2.7, 0, TAU); c.fill();
        }
        c.strokeStyle = "#28507f"; c.lineWidth = 6;
        foreach (var b in _brazos) c.strokeLine(b.Hx, b.Hy, b.Ex, b.Ey);
        // bufandas entre las manos
        for (int i = 0; i < _front.Length; i++)
        {
            if (!_bufandas[i]) continue;
            var (a, b) = (_brazos[i * 2], _brazos[i * 2 + 1]);
            c.beginPath(); c.moveTo(a.Mx, a.My); c.quadraticCurveTo((a.Mx + b.Mx) / 2, (a.My + b.My) / 2 + 6, b.Mx, b.My);
            c.strokeStyle = CEL; c.lineWidth = 6.5; c.stroke();
            c.strokeStyle = "#F4FAFF"; c.lineWidth = 2.2; c.stroke();
        }

        // banderitas y paraguas, en la mano derecha
        for (int i = 0; i < _front.Length; i++)
        {
            int e = _front[i].Extra; if (e != 2 && e != 3) continue;
            var br = _brazos[i * 2 + 1];
            double mx = br.Mx, my = br.My, k = _pos[i].K;
            c.strokeStyle = "#d9c28a"; c.lineWidth = 1.6; c.beginPath(); c.moveTo(mx, my + 3); c.lineTo(mx, my - 24 * k); c.stroke();
            if (e == 2) Banderita(c, mx, my, k, t, _front[i].Ph, E);
            else Paraguas(c, mx, my, k);
        }

        // cuerpos
        for (int n = 0; n < 4; n++)
        {
            c.fillStyle = n switch { 0 => "#10234a", 1 => "#1b3d6e", 2 => "#3f86b8", _ => "#a9c6e0" };
            for (int i = 0; i < _front.Length; i++)
            {
                if (_front[i].Col != n) continue;
                var (x, y, k, piso) = _pos[i];
                c.beginPath();
                c.moveTo(x - 9 * k, piso + 4); c.quadraticCurveTo(x - 8 * k, y + 22 * k, x - 10 * k, y + 11 * k);
                c.quadraticCurveTo(x - 7 * k, y + 5 * k, x, y + 5 * k); c.quadraticCurveTo(x + 7 * k, y + 5 * k, x + 10 * k, y + 11 * k);
                c.quadraticCurveTo(x + 8 * k, y + 22 * k, x + 9 * k, piso + 4); c.closePath();
                c.fill();
            }
        }
        foreach (var (x, y, k, _) in _pos) Ell(c, x, y, 5.2 * k, 6 * k, "#1d1c31");
        // luz en las cabezas
        c.strokeStyle = "rgba(190,228,255,.65)"; c.lineWidth = 1.4;
        foreach (var (x, y, k, _) in _pos)
        {
            c.beginPath(); c.ellipse(x, y, 5.2 * k, 6 * k, 0, Math.PI * 1.05, Math.PI * 1.7); c.stroke();
        }
        // bombos
        for (int i = 0; i < _front.Length; i++)
        {
            if (_front[i].Extra != 1) continue;
            var (x, y, k, _) = _pos[i];
            double cy = y + 19 * k;
            Ell(c, x - 2 * k, cy, 12 * k, 12 * k, "#2f6fa3"); Ell(c, x - 2 * k, cy, 9.5 * k, 9.5 * k, "#e8f2fb");
            Ell(c, x - 2 * k, cy, 3.4 * k, 3.4 * k, CEL);
            double g = Math.Abs(Math.Sin(Math.PI * (t * 3 + _front[i].Ph))) * Clamp(E);
            c.strokeStyle = "#e9d3a2"; c.lineWidth = 2; c.beginPath(); c.moveTo(x + 14 * k, cy - (4 + g * 10) * k); c.lineTo(x + 5 * k, cy - g * 5 * k); c.stroke();
        }
    }

    private static void Banderita(Lienzo c, double mx, double my, double k, double t, double ph, double E)
    {
        double On(double j) => Math.Sin(t * TAU * 50 / P + ph * 9 + j) * 2.6 * (.3 + E * .6);
        for (int j = 0; j < 3; j++)
        {
            double a = my - (24 - j * 5) * k, b = my - (19 - j * 5) * k;
            Poly(c, [mx, a, mx + 13 * k, a + On(1), mx + 26 * k, a + On(2.6), mx + 26 * k, b + On(2.6), mx + 13 * k, b + On(1), mx, b],
                j == 1 ? "#F4FAFF" : CEL);
        }
    }

    private static void Paraguas(Lienzo c, double mx, double my, double k)
    {
        double cy = my - 22 * k, R = 22 * k;
        for (int j = 0; j < 4; j++)
        {
            c.fillStyle = j % 2 == 1 ? "#F4FAFF" : "#62bbee"; c.beginPath(); c.moveTo(mx, cy - 11 * k);
            double xa = mx - R + j * R / 2, xb = xa + R / 2;
            c.quadraticCurveTo(Lerp(mx, xa, .75), cy - 10 * k, xa, cy);
            c.quadraticCurveTo((xa + xb) / 2, cy - 4 * k, xb, cy);
            c.quadraticCurveTo(Lerp(mx, xb, .75), cy - 10 * k, mx, cy - 11 * k); c.fill();
        }
    }

    // ---------------- jugadores ----------------
    // Anónimos, a contraluz y de espaldas. Pies en (0,0); unos 150 de alto.

    /// <param name="VecinoIzq">A quién abraza con ese brazo (-1: a nadie, puño en alto o festejo).</param>
    private sealed record Puesto(double Dx, double Y, double K, double Alto, int Izq, int Der, double Ph, double Abre,
        double Ladeo, double Cabeza, bool Atras, int VecinoIzq, int VecinoDer);

    // ronda: cuatro atrás y dos adelante. Los de adelante van un poco más juntos que en el boceto para abrazarse.
    private static readonly Puesto[] Ronda =
    [
        new(-100, 702, .97, .98, 1, 0, 0,    2, 3,  1,   true, -1, 1),
        new(-35,  696, .96, 1.05, 0, 0, .38, 0, -1, -1.5, true, 0, 2),
        new(32,   697, .96, .95, 0, 0, .71,  3, 1,  1,    true, 1, 3),
        new(98,   703, .97, 1.01, 0, 1, .16, 1, -4, -1,   true, 2, -1),
        new(-48,  731, 1.04, .97, 2, 0, .55, 4, 4,  1.5,  false, -1, 5),
        new(46,   734, 1.05, 1.02, 0, 2, .86, 2, -3, -1,  false, 4, -1),
    ];
    private static readonly int[] Orden = [1, 2, 0, 3, 4, 5];   // de atrás hacia adelante

    /// <summary>Estado de un jugador en el cuadro actual; los trazados se reutilizan.</summary>
    private sealed class Jugador
    {
        public double X, Y, Salto, Fase, Tuck, Puno, Inc, Listo;
        public bool Run;
        public readonly Trazado Entera = new(), Short = new(), Cuerpo = new();   // Entera: todo, con las piernas
        public readonly Trazado[] Abrazo = [new(), new()];
        public readonly bool[] Abraza = new bool[2];
    }

    private readonly Jugador[] _equipo = Enumerable.Range(0, 6).Select(_ => new Jugador()).ToArray();
    private readonly Trazado _franjaCel = new(), _franjaBlanca = new();

    // miembro afinado y curvo entre dos puntos (todas las piezas giran igual, para unirlas en un solo trazado)
    private static void Miembro(Trazado c, double ax, double ay, double bx, double by, double wa, double wb, double panza)
    {
        double l = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
        if (l == 0) l = 1;
        double nx = -(by - ay) / l, ny = (bx - ax) / l, mx = Lerp(ax, bx, .35), my = Lerp(ay, by, .35), m = (wa + wb) / 2 + panza;
        double ang = Math.Atan2(ny, nx);
        c.moveTo(ax + nx * wa, ay + ny * wa);
        c.quadraticCurveTo(mx + nx * m, my + ny * m, bx + nx * wb, by + ny * wb);
        c.arc(bx, by, wb, ang, ang - Math.PI, true);
        c.quadraticCurveTo(mx - nx * m, my - ny * m, ax - nx * wa, ay - ny * wa);
        c.arc(ax, ay, wa, ang + Math.PI, ang, true);
        c.closePath();
    }

    private static void BrazoCon(Trazado t, double sx, double sy, double ex, double ey, double mx, double my)
    {
        Miembro(t, sx, sy, ex, ey, 6, 3.9, .9); Miembro(t, ex, ey, mx, my, 3.9, 2.4, .9);
        t.moveTo(mx + 4, my); t.arc(mx, my, 4, 0, TAU, true); t.closePath();
    }

    // esqueleto: rodillas, tobillos, codos y manos según la pose
    private void Armar(int i, double t)
    {
        var r = Ronda[i];
        var j = _equipo[i];
        j.Entera.Clear(); j.Short.Clear(); j.Cuerpo.Clear();
        double inc = j.Inc = j.Run ? 13 : r.Ladeo;
        for (int n = 0; n < 2; n++)
        {
            int d = n == 0 ? -1 : 1;
            double hx, hy = -72, kx, ky, tx, ty, sentido, ex, ey, mx, my, sx;
            int vecino = n == 0 ? r.VecinoIzq : r.VecinoDer;
            if (j.Run)
            {
                double f = j.Fase + (d > 0 ? Math.PI : 0), z = Math.Sin(f), alto = Math.Max(0, Math.Cos(f)), b = -z;
                hx = d * 5; kx = 4 + z * 24; ky = -40 - alto * 7; tx = z * 36 - 8 - alto * 14; ty = -7 - alto * 26; sentido = 1;
                sx = inc + d * 16; ex = inc + d * 20 + b * 14; ey = -93; mx = inc + d * 14 + b * 30; my = -96 - Math.Max(0, b) * 16;
            }
            else
            {
                double s = j.Tuck, ab = r.Abre;
                hx = d * 7; kx = d * (10 + ab + s * (d > 0 ? 12 : 4)); ky = -39 - s * (d > 0 ? 10 : 2);
                tx = d * (11 + ab * 1.6 - s * (d > 0 ? 5 : 0)); ty = -7 - s * (d > 0 ? 17 : 30); sentido = d;
                int pose = d < 0 ? r.Izq : r.Der;
                double v = j.Puno * 5;
                sx = inc + d * 17;
                if (pose == 0) { ex = d * 37 + inc; ey = -110; mx = d * 54 + inc * .5; my = -122; }           // abrazo
                else if (pose == 1) { ex = d * 36 + inc; ey = -131; mx = d * 30 + inc; my = -160 - v; }        // puño en alto
                else { ex = d * 34 + inc; ey = -104; mx = d * 44 + inc; my = -130 - v; }                       // festejo abierto
            }

            Miembro(j.Entera, hx, hy, kx, ky, 8, 5, 1.6);                        // muslo
            Miembro(j.Entera, kx, ky, tx, ty, 4.8, 2.7, 2.1);                    // pantorrilla
            Miembro(j.Entera, tx, ty + 1, tx + sentido * 7, ty + 5, 3.6, 3, .4); // botín
            foreach (var parte in (ReadOnlySpan<Trazado>)[j.Short, j.Entera])
                Miembro(parte, hx * .8, hy - 4, Lerp(hx, kx, .58), Lerp(hy, ky, .58), 9.5, 8, .6);

            // abrazo: el brazo busca la espalda del vecino y queda por detrás de sus hombros
            double junto = 0;
            if (vecino >= 0 && !j.Run) junto = Ease(0, .35, t - Math.Max(j.Listo, _equipo[vecino].Listo));
            j.Abraza[n] = junto > 0;
            if (j.Abraza[n])
            {
                var v = _equipo[vecino];
                var rv = Ronda[vecino];
                // distancia en la vertical, en unidades propias
                double alto = (v.Y - v.Salto - (j.Y - j.Salto)) / (r.K * r.Alto), lejos = (v.X - j.X) / r.K;
                double manoX, manoY, codoX, codoY;
                if (r.Atras)          // por detrás de los hombros del vecino
                {
                    manoX = lejos - d * 6; manoY = alto - 113;
                    codoX = (sx + manoX) / 2; codoY = (-117 + manoY) / 2 - 6;
                }
                else if (d > 0)       // por encima: codo alto y la mano cae sobre el hombro
                {
                    manoX = lejos - d * 9; manoY = alto - 107;
                    codoX = (sx + manoX) / 2 - d * 4; codoY = (-117 + alto - 117) / 2 - 11;
                }
                else                  // por la espalda: codo bajo
                {
                    manoX = lejos - d * 4; manoY = alto - 101;
                    codoX = (sx + manoX) / 2; codoY = (-117 + manoY) / 2 + 8;
                }
                ex = Lerp(ex, codoX, junto); ey = Lerp(ey, codoY, junto);
                mx = Lerp(mx, manoX, junto); my = Lerp(my, manoY, junto);
                j.Abrazo[n].Clear();
                BrazoCon(j.Abrazo[n], sx, -117, ex, ey, mx, my);
            }
            else
            {
                BrazoCon(j.Cuerpo, sx, -117, ex, ey, mx, my);
                BrazoCon(j.Entera, sx, -117, ex, ey, mx, my);
            }
        }
        Cintura(j.Short); Cintura(j.Entera);
        Torso(j.Cuerpo, inc, r.Cabeza); Torso(j.Entera, inc, r.Cabeza);
    }

    private static void Cintura(Trazado t)   // del short
    {
        t.moveTo(-13, -82); t.quadraticCurveTo(-16, -72, -14, -66); t.lineTo(14, -66); t.quadraticCurveTo(16, -72, 13, -82); t.closePath();
    }

    // hombros anchos, cintura fina, cuello y cabeza
    private static void Torso(Trazado c, double inc, double cabeza)
    {
        c.moveTo(inc - 5, -127);
        c.quadraticCurveTo(inc - 9, -122, inc - 20, -120); c.quadraticCurveTo(inc - 24, -112, inc - 17, -106);
        c.quadraticCurveTo(inc * .5 - 11, -92, -12.5, -78); c.lineTo(12.5, -78);
        c.quadraticCurveTo(inc * .5 + 11, -92, inc + 17, -106); c.quadraticCurveTo(inc + 24, -112, inc + 20, -120);
        c.quadraticCurveTo(inc + 9, -122, inc + 5, -127); c.closePath();
        Miembro(c, inc, -123, inc * 1.1, -132, 4.8, 4.4, 0);
        double cx = inc * 1.15 + cabeza, giro = cabeza * .06;
        c.moveTo(cx + Math.Cos(giro) * 9, -140 + Math.Sin(giro) * 9);
        c.ellipse(cx, -140, 9, 10.8, giro, 0, TAU, true); c.closePath();
    }

    /// <summary>Coloca el lienzo en las coordenadas del jugador, con el corrimiento del borde de luz.</summary>
    private void Entrar(Lienzo c, int i, int pasada)
    {
        var r = Ronda[i];
        var j = _equipo[i];
        c.save(); c.translate(j.X, j.Y - j.Salto); c.scale(r.K, r.K * r.Alto);
        // borde de luz solo del lado de los reflectores (arriba y hacia el arco)
        if (pasada == 0) c.translate(2.6, -.6); else if (pasada == 1) c.translate(1, -2.4);
        c.fillStyle = pasada == 0 ? "#8fd4ff" : pasada == 1 ? "#c7a457" : r.Atras ? "#0b1733" : "#070f24";
    }

    /// <summary>El brazo que va por encima del hombro se pinta después de los cuerpos; los demás, antes.</summary>
    private void Abrazos(Lienzo c, bool atras, bool encima)
    {
        for (int i = 0; i < 6; i++)
        {
            if (Ronda[i].Atras != atras) continue;
            for (int n = 0; n < 2; n++)
            {
                if (!_equipo[i].Abraza[n] || (!atras && n == 1) != encima) continue;
                for (int pasada = 0; pasada < 3; pasada++) { Entrar(c, i, pasada); c.fill(_equipo[i].Abrazo[n]); c.restore(); }
            }
        }
    }

    private void Silueta(Lienzo c, int i)
    {
        var j = _equipo[i];
        for (int pasada = 0; pasada < 3; pasada++)
        {
            Entrar(c, i, pasada);
            if (pasada < 2) c.fill(j.Entera);   // el borde es de un solo color: un relleno alcanza
            else
            {
                var col = c.fillStyle;
                c.fill(j.Entera);
                c.fillStyle = "#122349"; c.fill(j.Short);
                c.fillStyle = col; c.fill(j.Cuerpo);
                Camiseta(c, j.Inc);
            }
            c.restore();
        }
    }

    // franjas apenas insinuadas en la penumbra
    private void Camiseta(Lienzo c, double inc)
    {
        _franjaCel.Clear(); _franjaBlanca.Clear();
        for (int i = 0; i < 5; i++)
        {
            double u = -1 + i * .42, u2 = u + .3;
            Poly(i % 2 == 1 ? _franjaBlanca : _franjaCel, [inc + u * 15, -119, inc + u2 * 15, -119, u2 * 11.5, -79, u * 11.5, -79]);
        }
        c.fillStyle = "rgba(116,199,242,.27)"; c.fill(_franjaCel);
        c.fillStyle = "rgba(240,248,255,.13)"; c.fill(_franjaBlanca);
    }

    private void Equipo(Lienzo c, double t)
    {
        if (t < 26 || t > 39.6) return;
        double W0 = _gcx - _ghw - 150, a = Ease(26, 26.6, t) * (1 - Ease(37.6, 39.6, t)), quieto = 1 - Ease(36.5, 38, t);
        c.globalAlpha = a;
        for (int i = 0; i < 6; i++)
        {
            var r = Ronda[i];
            var j = _equipo[i];
            double meta = W0 + r.Dx, sale = 26 + i * .09, llega = 28.3 + i % 3 * .22 + i * .05;
            double k = Clamp((t - sale) / (llega - sale)), av = 1 - Math.Pow(1 - k, 1.6);
            j.Run = k < .96;
            j.Listo = sale + .96 * (llega - sale);
            double onda = Math.Abs(Math.Sin(Math.PI * (t * 1.35 + r.Ph)));
            j.Salto = j.Run ? Math.Abs(Math.Sin(t * 9 + i)) * 5 : onda * 24 * quieto;
            j.X = Lerp(W0 - 540 + i * 82, meta, av); j.Y = r.Y;
            j.Fase = t * 10 + i * 1.7;
            j.Tuck = Clamp(j.Salto / 24); j.Puno = Math.Sin(t * TAU * 1.1 + i * 2);
        }
        for (int i = 0; i < 6; i++) Armar(i, t);   // después de ubicar a todos: los abrazos miran al vecino
        foreach (var j in _equipo) Ell(c, j.X, j.Y + 2, 24 - j.Salto * .4, 5.5, "rgba(0,25,14,.45)");
        for (int fila = 0; fila < 2; fila++)
        {
            Abrazos(c, fila == 0, false);
            foreach (var i in Orden) if (Ronda[i].Atras == (fila == 0)) Silueta(c, i);
            Abrazos(c, fila == 0, true);
        }
        c.globalAlpha = 1;
    }
}
