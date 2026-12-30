using System.Windows.Media;
using static Specs.Controls.Boceto;

namespace Specs.Controls;

/// <summary>Laboratorio Imposible: estructuras blancas en perspectiva isométrica que no podrían existir,
/// y una esfera que las recorre.</summary>
internal sealed class LaboratorioScene : ILoadScene
{
    private static readonly double C30 = Math.Cos(Math.PI / 6);
    private const string Top = "#ffffff", Left = "#c9d6df", Dark = "#93a9b8";

    // triángulo imposible: tres piezas en L iguales, giradas 120°. En la red triangular de lado U; N = lado del hueco.
    private const int N = 4;
    private static readonly int[] Pz = [-1, -2, N + 3, -2, 0, N + 1, 0, N, N + 1, -1, -2, -1];
    private static readonly Color[] Tones = [Color.FromRgb(0xfb, 0xfd, 0xfe), Color.FromRgb(0xb9, 0xca, 0xd5), Color.FromRgb(0x7f, 0x98, 0xa9)];

    private double W, H, S, CX, CY, U;
    private SceneLoad _load = SceneLoad.Empty;
    private readonly Trazado _face = new(), _edge = new();
    private readonly Color[] _cols = new Color[3];
    private Degradado? _shadow, _ball;

    private readonly record struct Mote(double X, double Y, double V, double P, Trazado Top, Trazado Left, Trazado Right);
    private Mote[] _motes = [];

    public void SetLoad(in SceneLoad load) => _load = load;

    public void Resize(double w, double h)
    {
        W = w; H = h; S = h / 768; CX = w * .7; CY = h * .56; U = 52 * S;
        _shadow = null;
        var R = new Rng(5);
        _motes = new Mote[26];
        for (int i = 0; i < _motes.Length; i++)
        {
            double x = R.Next(), y = R.Next(), z = R.Next(3, 9) * S, v = R.Next(.2, .6), p = R.Next(0, TAU);
            _motes[i] = new Mote(x, y, v, p,
                Shape([0, -z, C30 * z, -z / 2, 0, 0, -C30 * z, -z / 2]),
                Shape([-C30 * z, -z / 2, 0, 0, 0, z, -C30 * z, z / 2]),
                Shape([C30 * z, -z / 2, 0, 0, 0, z, C30 * z, z / 2]));
        }

        _face.Clear(); _edge.Clear();
        for (int k = 0; k < 12; k += 2)
        {
            double a = Pz[k], b = Pz[k + 1];
            double x = (a - N / 3.0 + (b - N / 3.0) / 2) * U, y = -(b - N / 3.0) * C30 * U;
            if (k == 0) { _face.moveTo(x, y); _edge.moveTo(x, y); }
            else { _face.lineTo(x, y); if (k <= 4) _edge.lineTo(x, y); }
        }
        _face.closePath();
    }

    private static Trazado Shape(ReadOnlySpan<double> p)
    {
        var t = new Trazado();
        t.moveTo(p[0], p[1]);
        for (int i = 2; i < p.Length; i += 2) t.lineTo(p[i], p[i + 1]);
        t.closePath();
        return t;
    }

    // ---------- isométrica ----------

    private static (double X, double Y) Iso(double x, double y, double z, double ox, double oy, double u)
        => (ox + (x - y) * C30 * u, oy + (x + y) * .5 * u - z * u);

    private void Box(Lienzo c, double x, double y, double z, double a, double b, double h, double ox, double oy, double u,
        string top = Top, string left = Left, string dark = Dark)
    {
        var p00 = Iso(x, y, z + h, ox, oy, u);
        var p10 = Iso(x + a, y, z + h, ox, oy, u);
        var p11 = Iso(x + a, y + b, z + h, ox, oy, u);
        var p01 = Iso(x, y + b, z + h, ox, oy, u);
        var f01 = Iso(x, y + b, z, ox, oy, u);
        var f11 = Iso(x + a, y + b, z, ox, oy, u);
        var f10 = Iso(x + a, y, z, ox, oy, u);
        Poly(c, [p00.X, p00.Y, p10.X, p10.Y, p11.X, p11.Y, p01.X, p01.Y], top);
        Poly(c, [p01.X, p01.Y, p11.X, p11.Y, f11.X, f11.Y, f01.X, f01.Y], left);
        Poly(c, [p10.X, p10.Y, p11.X, p11.Y, f11.X, f11.Y, f10.X, f10.Y], dark);
        Line(c, [p01.X, p01.Y, p11.X, p11.Y, p10.X, p10.Y], "rgba(255,255,255,.8)", 1.4 * S);
    }

    // ---------- capa fija ----------

    public void Still(Lienzo c, double w, double h)
    {
        c.fillStyle = Vg(c, 0, H, "#eef4f7", "#dce7ed", "#c4d4dd"); c.fillRect(0, 0, W, H);
        // salas: rombos grandes, muy suaves
        double u = 118 * S;
        for (int i = -2; i < 9; i++)
            for (int j = -2; j < 5; j++)
            {
                double x = (i + (j % 2 != 0 ? .5 : 0)) * C30 * 2 * u, y = j * 1.5 * u;
                c.globalAlpha = .5;
                Poly(c, [x, y - u, x + C30 * u, y - u / 2, x, y, x - C30 * u, y - u / 2], "#f7fafc");
                Poly(c, [x - C30 * u, y - u / 2, x, y, x, y + u, x - C30 * u, y + u / 2], "#dfe9ee");
                Poly(c, [x + C30 * u, y - u / 2, x, y, x, y + u, x + C30 * u, y + u / 2], "#cddbe3");
                c.globalAlpha = 1;
            }
        Rect(c, 0, 0, W, H, "rgba(228,238,243,.45)");
        // escaleras y plataformas que no cierran
        Box(c, 0, -3.4, 8 * .55 - .55, 3, 3.4, .55, 340 * S, 640 * S, 25 * S);
        for (int i = 7; i >= 0; i--) Box(c, 0, i, 0, 3, 1, (8 - i) * .55, 340 * S, 640 * S, 25 * S);
        Room(c, 1240 * S * W / (1366 * S), 250 * S, 30 * S);
        Box(c, 2, -1, 1.2, 1, 5, .5, 590 * S, 668 * S, 22 * S);
        Box(c, -2, 3, 1.2, 4, 1, .5, 590 * S, 668 * S, 22 * S);
    }

    private void Room(Lienzo c, double ox, double oy, double u)
    {
        Box(c, -2, -2, 0, 4, 4, .5, ox, oy, u);
        Box(c, -2, -2, .5, .5, 4, 3, ox, oy, u);
        Box(c, -1.5, -2, .5, 3.5, .5, 3, ox, oy, u);
        // arco
        var a = Iso(-.6, -1.5, .5, ox, oy, u);
        var b = Iso(-.6, -1.5, 2.1, ox, oy, u);
        var d = Iso(-.2, -1.5, 2.6, ox, oy, u);
        var e = Iso(.4, -1.5, 2.6, ox, oy, u);
        var f = Iso(.8, -1.5, 2.1, ox, oy, u);
        var g = Iso(.8, -1.5, .5, ox, oy, u);
        Poly(c, [a.X, a.Y, b.X, b.Y, d.X, d.Y, e.X, e.Y, f.X, f.Y, g.X, g.Y], "#5f8196");
    }

    // ---------- capa móvil ----------

    private void Tribar(Lienzo c, double x, double y, double rot, ReadOnlySpan<Color> cols)
    {
        c.save(); c.translate(x, y); c.rotate(rot);
        for (int i = 0; i < 3; i++)
        {
            c.save(); c.rotate(-i * TAU / 3);
            c.fillStyle = cols[i]; c.fill(_face);
            c.strokeStyle = cols[i]; c.lineWidth = 1 * S; c.stroke(_face);
            c.strokeStyle = "rgba(255,255,255,.75)"; c.lineWidth = 1.6 * S; c.stroke(_edge);
            c.restore();
        }
        c.restore();
    }

    private void Ball(Lienzo c, double x, double y, double r, double a)
    {
        Oval(c, x + 3 * S, y + r * .95, r * .9, r * .28, "rgba(40,66,86,.22)");
        if (_ball is null)
        {
            _ball = c.createRadialGradient(-.35, -.4, .1, 0, 0, 1);
            _ball.addColorStop(0, "#fff"); _ball.addColorStop(.3, "#ff9d88"); _ball.addColorStop(1, "#d8432f");
        }
        c.save(); c.translate(x, y); c.scale(r, r); c.fillStyle = _ball; c.beginPath(); c.arc(0, 0, 1, 0, TAU); c.fill(); c.restore();
        c.save(); c.translate(x, y); c.rotate(a);
        c.strokeStyle = "rgba(120,20,10,.35)"; c.lineWidth = r * .16;
        c.beginPath(); c.ellipse(0, 0, r * .92, r * .34, 0, 0, Math.PI); c.stroke();
        c.restore();
    }

    /// <summary>Pila que sube y baja: tantos bloques como uso.</summary>
    private void Cubes(Lienzo c, double x, double y, double u, double t, double k)
    {
        const int n = 6;
        for (int i = 0; i < n; i++)
            for (int j = 0; j < 2; j++)
            {
                double v = Clamp(k * n * 1.15 - i + .25 * Math.Sin(t * 1.6 + i + j), 0, 1);
                if (v <= .02) { Box(c, i * 1.25, j * 1.25, 0, 1, 1, .08, x, y, u, "#f3f7f9", "#d3dfe6", "#b4c5d0"); continue; }
                double h = v * (1 + i * .42);
                var (top, left, dark) = i < 3 ? ("#7fd6c8", "#4fb3a5", "#358a7f") : i < 5 ? ("#ffd27a", "#e8ab43", "#bf8226") : ("#ff9d88", "#e4634d", "#b94231");
                Box(c, i * 1.25, j * 1.25, 0, 1, 1, h, x, y, u, top, left, dark);
            }
    }

    private static Color Mix(Color a, Color b, double m)
    {
        static byte V(byte a, byte b, double m) => (byte)Math.Floor(Lerp(a, b, m) + .5);
        return Color.FromRgb(V(a.R, b.R, m), V(a.G, b.G, m), V(a.B, b.B, m));
    }

    public void Draw(Lienzo c, double w, double h, double t)
    {
        double e = t % 30 - 22, k = e > 0 && e < 5 ? Sm(e / 5) : e >= 5 ? 1 : 0;
        double turn = Math.Floor(t / 30) + k, rot = turn * TAU / 3, lift = Math.Sin(t * .7) * 5 * S;
        if (_shadow is null)
        {
            _shadow = c.createRadialGradient(0, 0, 0, 0, 0, 260 * S);
            _shadow.addColorStop(0, "rgba(40,66,86,.30)"); _shadow.addColorStop(1, "rgba(40,66,86,0)");
        }
        c.save(); c.translate(CX, CY + 210 * S); c.scale(1, .2); c.fillStyle = _shadow; c.fillRect(-270 * S, -270 * S, 540 * S, 540 * S); c.restore();
        // al girar 120° los tonos se intercambian y la figura vuelve a ser la misma
        int q = (int)Math.Floor(turn);
        var cols = _cols;
        for (int i = 0; i < 3; i++) cols[i] = Mix(Tones[((i + q) % 3 + 3) % 3], Tones[((i + q + 1) % 3 + 3) % 3], k % 1);
        Tribar(c, CX, CY + lift, rot, cols);
        // la esfera recorre los tres brazos sin bajar nunca
        double sp = t * .11 % 1 * 3;
        int seg = (int)Math.Floor(sp);
        double f = sp - seg, a = (N + 3) * U / Math.Sqrt(3);
        (double X, double Y) Corner(int i) => (Math.Cos(i * TAU / 3 - Math.PI / 2 + rot) * a, Math.Sin(i * TAU / 3 - Math.PI / 2 + rot) * a);
        var A = Corner(seg);
        var B = Corner(seg + 1);
        double hop = e > 0 && e < 5 ? Math.Sin(e / 5 * Math.PI) * 60 * S : 0;
        Ball(c, CX + Lerp(A.X, B.X, f), CY + lift + Lerp(A.Y, B.Y, f) - hop, 21 * S, t * 4);
        double o2 = t * .22 % 2, f2 = o2 < 1 ? o2 : 2 - o2;
        var p2 = Iso(1.5, 7.5 - f2 * 7, .55 + f2 * 7 * .55 + .35, 340 * S, 640 * S, 25 * S);
        Ball(c, p2.X, p2.Y - Math.Abs(Math.Sin(f2 * 7 * Math.PI)) * 13 * S, 10 * S, -t * 5);
        Cubes(c, W * .815, 590 * S, 27 * S, t, _load.Cpu);
        foreach (var m in _motes)
        {
            double X = (m.X * W + t * m.V * 14 * S) % W, Y = m.Y * H + Math.Sin(t * m.V + m.P) * 16 * S;
            c.save(); c.translate(X, Y); c.globalAlpha = .55;
            c.fillStyle = "#fff"; c.fill(m.Top);
            c.fillStyle = "#c3d2dc"; c.fill(m.Left);
            c.fillStyle = "#9db3c1"; c.fill(m.Right);
            c.restore();
        }
    }
}
