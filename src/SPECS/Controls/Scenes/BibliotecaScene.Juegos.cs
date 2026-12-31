using Specs.Core;
using static Specs.Controls.Boceto;

namespace Specs.Controls;

/// <summary>Portadas de los juegos inventados de la biblioteca. Cada una se dibuja en una caja de cualquier proporción.</summary>
internal sealed partial class BibliotecaScene
{
    private sealed record Game(string Title, string Tag, string Tint, Action<Lienzo, double, double, double> Paint);

    private static readonly Game[] Games =
    [
        new("Faro del Sur", "Misterio", "#5fd0c5", Faro), new("Turbo Pampa", "Carreras", "#ff8a4c", Pampa),
        new("Cuervos de Papel", "Aventura", "#f0d8ff", Cuervos), new("Órbita Nueve", "Estrategia", "#ffc65c", Orbita),
        new("Barro y Corona", "Rol", "#ffb38a", Barro), new("Hondo", "Exploración", "#6fe0ff", Hondo),
        new("Jardín de Cobre", "Ingenio", "#e9a15c", Jardin), new("Nieve Negra", "Supervivencia", "#d7e2ff", Nieve),
    ];

    private static void Stars(Lienzo c, double w, double h, int n, uint seed, double t)
    {
        var r = new Rng(seed);
        for (int i = 0; i < n; i++)
        {
            double x = r.Next(0, w), y = r.Next(0, h), z = r.Next(.5, 1.7);
            c.fillStyle = Lienzo.Rgba(255, 255, 255, .35 + .4 * Math.Abs(Math.Sin(t * .8 + i))); c.fillRect(x, y, z, z);
        }
    }

    private static void Faro(Lienzo c, double w, double h, double t)
    {
        double u = h / 250, x = w * .66, y = h * .72;
        Rect(c, 0, 0, w, h, Vg(c, 0, h, "#0b1430", "#1f3a5c", "#3f7a86"));
        Stars(c, w, h * .5, (int)(w / 7), 5, t);
        double a = t * .5;
        for (int k = 0; k < 2; k++)
        {
            double b = a + k * Math.PI, sx = Math.Cos(b), len = w * 1.1;
            Poly(c, [x, y - 118 * u, x + sx * len, y - 118 * u - 46 * u * (1 - Math.Abs(sx) * .2), x + sx * len, y - 118 * u + 40 * u], Lienzo.Rgba(255, 240, 180, .07 + .17 * Math.Abs(sx)));
        }
        Poly(c, [x - 74 * u, y + 12 * u, x - 40 * u, y - 16 * u, x + 10 * u, y - 24 * u, x + 60 * u, y - 8 * u, x + 100 * u, y + 14 * u], "#0c1622");
        Poly(c, [x - 15 * u, y - 14 * u, x - 9 * u, y - 104 * u, x + 9 * u, y - 104 * u, x + 15 * u, y - 14 * u], Hg(c, x - 15 * u, x + 15 * u, "#f3ead8", "#b9a990"));
        for (int i = 0; i < 2; i++) { double q = y - (44 + i * 34) * u, s = 13 - i * 2.4; Poly(c, [x - s * u, q, x - (s - 1.1) * u, q - 15 * u, x + (s - 1.1) * u, q - 15 * u, x + s * u, q], "#c8412f"); }
        Rect(c, x - 13 * u, y - 108 * u, 26 * u, 5 * u, "#1b2330"); Rect(c, x - 8 * u, y - 124 * u, 16 * u, 16 * u, "#fff0b0"); Poly(c, [x - 11 * u, y - 124 * u, x, y - 136 * u, x + 11 * u, y - 124 * u], "#c8412f");
        Glow(c, x, y - 116 * u, 46 * u, Lienzo.Rgba(255, 236, 170), .7);
        for (int k = 0; k < 4; k++)
        {
            double q = y + (6 + k * 18) * u;
            c.beginPath(); c.moveTo(0, h); c.lineTo(0, q);
            for (double p = 0; p <= w + 12; p += 12) c.lineTo(p, q + Math.Sin(p / (17 * u) + t * (1 + k * .3) + k) * 3 * u);
            c.lineTo(w, h); c.closePath(); c.fillStyle = new[] { "#255a6c", "#1b4a5e", "#133a50", "#0c2a3e" }[k]; c.fill();
        }
    }

    private static void Pampa(Lienzo c, double w, double h, double t)
    {
        double u = h / 250, m = w * .5, z = h * .55;
        Rect(c, 0, 0, w, h, Vg(c, 0, z, "#3a1550", "#c2385a", "#ffb04c"));
        Oval(c, m, z - 14 * u, 52 * u, 52 * u, Vg(c, z - 66 * u, z + 38 * u, "#fff0a0", "#ff7a4a"));
        for (int i = 0; i < 4; i++) Rect(c, m - 60 * u, z - 30 * u + i * 12 * u, 120 * u, 2.4 * u, Lienzo.Rgba(150, 40, 80, .5));
        Rect(c, 0, z, w, h - z, Vg(c, z, h, "#5c2a3e", "#1c0f22"));
        foreach (double x in new[] { w * .14, w * .87 }) { Rect(c, x - 3 * u, z - 22 * u, 6 * u, 24 * u, "#1d0f1e"); Oval(c, x, z - 34 * u, 30 * u, 14 * u, "#1d0f1e"); Oval(c, x + 14 * u, z - 27 * u, 20 * u, 10 * u, "#1d0f1e"); }
        Poly(c, [m - 5 * u, z, m + 5 * u, z, m + 130 * u, h, m - 130 * u, h], "#231726");
        for (int i = 0; i < 6; i++)
        {
            double k = (i / 6.0 + t * .55) % 1, q = z + (h - z) * k * k, n = 1 + k * k * 6;
            Rect(c, m - n * .5 * u, q, n * u, 4 + 16 * k * k * u, "#ffd68a");
        }
        double cx = m + Math.Sin(t * .8) * 12 * u, cy = h * .84;
        Oval(c, cx, cy + 17 * u, 42 * u, 5 * u, Lienzo.Rgba(0, 0, 0, .5));
        Poly(c, [cx - 36 * u, cy + 14 * u, cx - 38 * u, cy - 4 * u, cx - 26 * u, cy - 9 * u, cx - 17 * u, cy - 24 * u, cx + 17 * u, cy - 24 * u, cx + 26 * u, cy - 9 * u, cx + 38 * u, cy - 4 * u, cx + 36 * u, cy + 14 * u], Vg(c, cy - 24 * u, cy + 14 * u, "#ff6a3c", "#8a1f2c"));
        Poly(c, [cx - 21 * u, cy - 9 * u, cx - 14 * u, cy - 21 * u, cx + 14 * u, cy - 21 * u, cx + 21 * u, cy - 9 * u], "#27182c");
        foreach (int s in new[] { -1, 1 }) { Rect(c, cx + s * 27 * u - 8 * u, cy - 1 * u, 16 * u, 5 * u, "#ff6a4a"); Rect(c, cx + s * 28 * u - 6 * u, cy + 13 * u, 12 * u, 7 * u, "#0d080f"); Glow(c, cx + s * 27 * u, cy + 1 * u, 22 * u, Lienzo.Rgba(255, 90, 60), .6); }
    }

    private static void Cuervos(Lienzo c, double w, double h, double t)
    {
        double u = h / 250;
        Rect(c, 0, 0, w, h, Vg(c, 0, h, "#2a1b48", "#6a4a92", "#d79ac0"));
        Oval(c, w * .62, h * .3, 44 * u, 44 * u, "#fff3e0"); Glow(c, w * .62, h * .3, 120 * u, Lienzo.Rgba(255, 230, 220), .4);
        string[] tone = ["#8a66ac", "#5f4688", "#3c2c62"];
        for (int k = 0; k < 3; k++)
        {
            var r = new Rng((uint)(k * 9 + 4)); double y = h * (.62 + k * .13), x = -30 * u;
            while (x < w) { double d = r.Next(50, 100) * u, a = r.Next(26, 62) * u; Poly(c, [x, y + 60 * u, x + d * .5, y - a, x + d, y + 60 * u], tone[k]); Poly(c, [x + d * .5, y - a, x + d, y + 60 * u, x + d * .56, y + 60 * u], Lienzo.Rgba(20, 10, 40, .2)); x += d * .62; }
            Rect(c, 0, y + 50 * u, w, h, tone[k]);
        }
        for (int i = 0; i < 6; i++)
        {
            double k = (t * .05 + i * .19) % 1.2 - .1, x = k * w, y = h * (.2 + (i * .37 % 1) * .4) + Math.Sin(t + i) * 5 * u, f = Math.Sin(t * 4 + i * 2) * 13 * u, s = (.7 + i % 3 * .25) * u;
            Poly(c, [x - 24 * s, y - f * .9, x, y, x - 5 * s, y + 9 * s], "#1a1126"); Poly(c, [x + 20 * s, y - f, x, y, x + 7 * s, y + 9 * s], "#33244a");
            Poly(c, [x - 14 * s, y + 8 * s, x + 16 * s, y - 2 * s, x + 4 * s, y + 7 * s], "#120b1c"); Poly(c, [x + 16 * s, y - 2 * s, x + 25 * s, y + 1 * s, x + 15 * s, y + 3 * s], "#ffb45c");
        }
    }

    private static void Orbita(Lienzo c, double w, double h, double t)
    {
        double u = h / 250, x = w * .56, y = h * .5, r = 62 * u;
        Rect(c, 0, 0, w, h, Vg(c, 0, h, "#070817", "#17123a", "#2c1746"));
        Stars(c, w, h, (int)(w / 4), 9, t);
        Glow(c, x, y, r * 2.6, Lienzo.Rgba(255, 170, 90), .34);
        c.save(); c.translate(x, y); c.rotate(-.38); Ring(true); c.restore();
        var g = c.createLinearGradient(x - r, y - r, x + r, y + r); g.addColorStop(0, "#ffe0a0"); g.addColorStop(.5, "#e8804a"); g.addColorStop(1, "#4a1d3a");
        Oval(c, x, y, r, r, g);
        c.save(); c.beginPath(); c.arc(x, y, r, 0, Math.Tau); c.clip();
        for (int i = 0; i < 5; i++) Oval(c, x + Math.Sin(t * .2 + i) * 6 * u, y - r + (14 + i * 25) * u, r * 1.1, 5 * u, Lienzo.Rgba(120, 40, 50, .24), -.38);
        c.restore();
        c.save(); c.translate(x, y); c.rotate(-.38); Ring(false); c.restore();
        double a = t * .5, sx = x + Math.Cos(a) * r * 2.1, sy = y + Math.Sin(a) * r * .9;
        Line(c, [sx, sy, sx + Math.Sin(a) * 32 * u, sy - Math.Cos(a) * 15 * u], Lienzo.Rgba(110, 230, 255, .7), 2.6 * u);
        Oval(c, sx, sy, 4.6 * u, 4.6 * u, "#eafcff"); Glow(c, sx, sy, 18 * u, Lienzo.Rgba(120, 230, 255), .7);

        void Ring(bool back)
        {
            foreach (var (k, col) in new[] { (1.45, "#ffd9a0"), (1.66, "#c98a6a"), (1.84, "#8a5a72") })
            { c.beginPath(); c.ellipse(0, 0, r * k, r * k * .26, 0, back ? Math.PI : 0, back ? Math.Tau : Math.PI); c.strokeStyle = col; c.lineWidth = r * .1; c.stroke(); }
        }
    }

    private static void Barro(Lienzo c, double w, double h, double t)
    {
        double u = h / 250, m = w * .54, y = h * .7;
        Rect(c, 0, 0, w, h, Vg(c, 0, h, "#f0b98a", "#d9785a", "#6a2f38"));
        Oval(c, w * .28, h * .26, 30 * u, 30 * u, "#fff0c8");
        for (int k = 0; k < 2; k++) for (int i = 0; i < 7; i++) Oval(c, w * i / 6, y + (k * 22 - 4) * u, w * .16, (34 - k * 8) * u, k == 0 ? "#b8604e" : "#7c3a3e");
        void Tower(double x, double a, double b, string f, bool roof)
        {
            Rect(c, x - a * u, y - b * u, a * 2 * u, b * u + 20 * u, f); Rect(c, x + a * .2 * u, y - b * u, a * .8 * u, b * u + 20 * u, Lienzo.Rgba(30, 8, 20, .28));
            if (roof) Poly(c, [x - (a + 4) * u, y - b * u, x, y - (b + a * 2.1) * u, x + (a + 4) * u, y - b * u], "#4a1f34");
            else for (int i = -1; i <= 1; i++) Rect(c, x + (i * a * .8 - 3) * u, y - (b + 7) * u, 6 * u, 8 * u, f);
            c.fillStyle = "#ffd27a"; c.fillRect(x - 2.4 * u, y - b * .7 * u, 5 * u, 9 * u);
        }
        Tower(m - 44 * u, 14, 72, "#8a4a48", true); Tower(m + 46 * u, 13, 62, "#8a4a48", true); Rect(c, m - 44 * u, y - 42 * u, 90 * u, 62 * u, "#743a40"); Tower(m, 19, 104, "#9a5650", false);
        c.beginPath(); c.arc(m, y + 2 * u, 11 * u, Math.PI, Math.Tau); c.lineTo(m + 11 * u, y + 20 * u); c.lineTo(m - 11 * u, y + 20 * u); c.closePath(); c.fillStyle = "#2a1020"; c.fill();
        double f = Math.Sin(t * 3) * 4 * u; Line(c, [m, y - 110 * u, m, y - 142 * u], "#2a1020", 2 * u); Poly(c, [m, y - 142 * u, m + 28 * u, y - 135 * u + f, m, y - 126 * u], "#ffcf5a");
        for (int i = 0; i < 7; i++) Oval(c, w * i / 6, h * .98, w * .17, 38 * u, "#3a1a26");
    }

    private static void Hondo(Lienzo c, double w, double h, double t)
    {
        double u = h / 250, x = w * .5 + Math.Sin(t * .4) * 10 * u, y = h * .46 + Math.Sin(t * .9) * 5 * u;
        Rect(c, 0, 0, w, h, Vg(c, 0, h, "#0f6a86", "#0a3557", "#050f26"));
        for (int i = 0; i < 4; i++) Poly(c, [w * (.1 + i * .27), 0, w * (.17 + i * .27), 0, w * (.02 + i * .27), h * .8, w * (-.12 + i * .27), h * .8], Lienzo.Rgba(190, 255, 255, .05));
        Poly(c, [x + 46 * u, y - 4 * u, x + w * .7, y - 30 * u, x + w * .7, y + 74 * u, x + 46 * u, y + 10 * u], Lienzo.Rgba(255, 245, 180, .17));
        Oval(c, x, y, 52 * u, 25 * u, Vg(c, y - 25 * u, y + 25 * u, "#ffd257", "#d9822c")); Poly(c, [x - 46 * u, y - 4 * u, x - 72 * u, y - 18 * u, x - 72 * u, y + 18 * u, x - 46 * u, y + 6 * u], "#b8622a");
        Rect(c, x - 14 * u, y - 40 * u, 26 * u, 20 * u, "#e59a34"); Rect(c, x + 2 * u, y - 54 * u, 4 * u, 16 * u, "#8a4a24");
        for (int i = 0; i < 3; i++) { Oval(c, x - 22 * u + i * 22 * u, y - 1 * u, 8 * u, 8 * u, "#7a3f1e"); Oval(c, x - 22 * u + i * 22 * u, y - 1 * u, 5.6 * u, 5.6 * u, "#c9f7ff"); }
        for (int i = 0; i < 4; i++)
        {
            double jx = w * (.12 + i * .26), jy = h * (.7 + i % 2 * .13) + Math.Sin(t * .8 + i) * 8 * u, s = (9 + i % 3 * 4) * u, k = 1 + .12 * Math.Sin(t * 2 + i);
            c.beginPath(); c.ellipse(jx, jy, s * k, s, 0, Math.PI, Math.Tau); c.closePath(); c.fillStyle = Lienzo.Rgba(255, 150, 220, .6); c.fill(); Glow(c, jx, jy, s * 3, Lienzo.Rgba(255, 130, 220), .4);
            for (int j = -1; j <= 1; j++) Line(c, [jx + j * s * .5, jy, jx + j * s * .5 + Math.Sin(t * 2 + j + i) * 3 * u, jy + s * 1.7], Lienzo.Rgba(255, 180, 230, .5), 1.4 * u);
        }
        for (int i = 0; i < 10; i++) { double k = (t * .12 + i * .13) % 1; Oval(c, x - 70 * u + Math.Sin(i * 3 + t) * 8 * u, y - k * h * .5, (1 + i % 3) * u, (1 + i % 3) * u, Lienzo.Rgba(220, 255, 255, .5 * (1 - k))); }
    }

    private static void Jardin(Lienzo c, double w, double h, double t)
    {
        double u = h / 250;
        Rect(c, 0, 0, w, h, Vg(c, 0, h, "#12302c", "#1f5346", "#0e241f"));
        c.strokeStyle = Lienzo.Rgba(210, 240, 220, .16); c.lineWidth = 2 * u;
        for (double x = w * .5 % (44 * u); x < w; x += 44 * u) { c.beginPath(); c.moveTo(x, 0); c.lineTo(x, h); c.stroke(); }
        for (int i = 1; i < 5; i++) { c.beginPath(); c.moveTo(0, i * 48 * u); c.lineTo(w, i * 48 * u); c.stroke(); }
        Glow(c, w * .5, h * .3, h * .8, Lienzo.Rgba(255, 220, 150), .26);
        int n = Math.Max(3, (int)(w / (62 * u)));
        for (int i = 0; i < n; i++)
        {
            double x = w * (i + .5) / n, top = h * (.34 + i * .37 % 1 * .3), sway = Math.Sin(t * .7 + i) * 5 * u, r = (15 + i % 3 * 5) * u;
            c.beginPath(); c.moveTo(x, h); c.quadraticCurveTo(x - 8 * u, (h + top) / 2, x + sway, top); c.strokeStyle = "#8a5a2c"; c.lineWidth = 4 * u; c.stroke();
            foreach (int s in new[] { -1, 1 }) Oval(c, x + s * 13 * u, h * .82 - i % 2 * 14 * u, 14 * u, 5 * u, "#2f8a6a", s * .5);
            c.save(); c.translate(x + sway, top); c.rotate(t * (i % 2 == 0 ? .5 : -.5) + i);
            for (int k = 0; k < 8; k++) { c.rotate(Math.PI / 4); Oval(c, r * .82, 0, r * .42, r * .24, k % 2 == 0 ? "#e8a35a" : "#c4703a"); }
            Oval(c, 0, 0, r * .56, r * .56, "#7a4522"); Oval(c, 0, 0, r * .4, r * .4, "#ffd98a"); Oval(c, 0, 0, r * .16, r * .16, "#5a2f18");
            c.restore();
        }
        Rect(c, 0, h * .94, w, h * .06, "#07140f");
    }

    private static void Nieve(Lienzo c, double w, double h, double t)
    {
        double u = h / 250;
        Rect(c, 0, 0, w, h, Vg(c, 0, h, "#dfe6f4", "#a9b7d2", "#5c6a88"));
        Poly(c, [w * .5 - 170 * u, h, w * .5 + 20 * u, h * .16, w * .5 + 190 * u, h], "#6f7d9b"); Poly(c, [w * .5 + 20 * u, h * .16, w * .5 + 190 * u, h, w * .5 + 50 * u, h], "#515d7a");
        Poly(c, [w * .5 - 22 * u, h * .34, w * .5 + 20 * u, h * .16, w * .5 + 60 * u, h * .35, w * .5 + 34 * u, h * .31, w * .5 + 16 * u, h * .37, w * .5 - 2 * u, h * .31], "#f6f8ff");
        Poly(c, [0, h * .74, w * .4, h * .62, w, h * .82, w, h, 0, h], "#2c3246"); Poly(c, [0, h * .87, w * .6, h * .78, w, h * .9, w, h, 0, h], "#171b29");
        double x = w * .4, y = h * .655;
        Line(c, [x + 9 * u, y - 14 * u, x + 13 * u, y + 13 * u], "#0c0e16", 1.8 * u); Poly(c, [x - 7 * u, y + 8 * u, x - 5 * u, y - 16 * u, x + 5 * u, y - 17 * u, x + 7 * u, y + 8 * u], "#d8452f"); Rect(c, x - 11 * u, y - 14 * u, 6 * u, 14 * u, "#2a3046");
        Oval(c, x, y - 22 * u, 5.6 * u, 6 * u, "#12141d"); Rect(c, x - 5 * u, y + 7 * u, 3.6 * u, 9 * u, "#0c0e16"); Rect(c, x + 2 * u, y + 7 * u, 3.6 * u, 9 * u, "#0c0e16");
        Glow(c, x + 8 * u, y - 15 * u, 24 * u, Lienzo.Rgba(255, 210, 120), .7);
        var r = new Rng(3); c.fillStyle = Lienzo.Rgba(14, 16, 26, .8);
        for (int i = 0; i < 60; i++) { double k = r.Next(0, 1), z = r.Next(1, 2.8) * u, v = r.Next(.04, .1), xx = (r.Next(0, w) + Math.Sin(t + i) * 8 * u + t * 12 * u) % (w + 8); c.beginPath(); c.arc(xx, (k + t * v) % 1 * h, z, 0, Math.Tau); c.fill(); }
    }
}
