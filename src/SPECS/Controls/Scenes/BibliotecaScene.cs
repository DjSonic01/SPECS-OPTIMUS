using Specs.Core;
using static Specs.Controls.Boceto;

namespace Specs.Controls;

/// <summary>
/// Biblioteca de Juegos: una pantalla de sillón con un juego destacado, una fila de portadas que se recorre sola y los datos de
/// la PC al pie. Los juegos son inventados. Trabaja en 1600 × 900, con el menú del programa a la izquierda.
/// </summary>
internal sealed partial class BibliotecaScene : ILoadScene
{
    private const double W = 1600, H = 900, Left = 306, Right = 1572, CardW = 158, CardH = 232, Gap = 24, CardY = 480;
    private const double Turn = 5;   // segundos por portada
    private const string Font = "Poppins", Ink = "#f7f1ff", Dim = "#b7a9cf", Coral = "#ff7f66";

    private readonly Calcos _calcos = new();
    private SceneLoad _load = SceneLoad.Empty;
    private double _k, _ox, _oy;

    public void SetLoad(in SceneLoad load) => _load = load;

    public void Resize(double w, double h)
    {
        _calcos.Clear();
        _k = Math.Max(w / W, h / H);
        _ox = w - W * _k; _oy = (h - H * _k) * .3;
    }

    public void Still(Lienzo c, double w, double h)
    {
        c.save(); c.translate(_ox, _oy); c.scale(_k, _k);
        Rect(c, -400, -200, 2400, 1300, Vg(c, 0, H, "#1b1230", "#150e26", "#0f0a1c"));
        Glow(c, 1500, 40, 900, Lienzo.Rgba(255, 110, 120), .16); Glow(c, 320, 900, 800, Lienzo.Rgba(90, 90, 255), .15);
        // barra compacta
        Round(c, 30, 30, 62, 840, 24, Lienzo.Rgba(255, 255, 255, .05));
        for (int i = 0; i < 6; i++)
        {
            double y = 82 + i * 74;
            if (i == 1) { Round(c, 38, y - 23, 46, 46, 15, Coral); }
            Icon(c, i, 61, y, i == 1 ? "#1b1230" : Dim);
        }
        Round(c, Left - 10, 762, Right - Left + 20, 112, 26, Lienzo.Rgba(255, 255, 255, .055));
        c.restore();
    }

    public void Draw(Lienzo c, double w, double h, double t)
    {
        double turn = t / Turn;
        int at = (int)Math.Floor(turn);
        double part = turn - at, move = Sm(Math.Min(1, part * 7));   // la fila avanza al principio de cada turno
        c.save(); c.translate(_ox, _oy); c.scale(_k, _k);
        Hero(c, t, at, part);

        Text(c, L.T("Tu biblioteca"), 24, Left, 443, Ink, "left");
        double step = CardW + Gap, slide = (at - 1 + move) * step;
        c.save(); c.beginPath(); c.rect(Left - 190, CardY - 22, W - Left + 190, CardH + 60); c.clip();
        for (int i = at - 2; i < at + 9; i++)
        {
            double x = Left + 14 + i * step - slide, focus = i == at ? move : i == at - 1 ? 1 - move : 0;
            if (x > W + 10) continue;
            double fade = Clamp((x - Left + step * .75) / (step * .6), 0, 1);   // las que ya pasaron se apagan antes de llegar al menú
            if (fade <= 0) continue;
            Card(c, ((i % Games.Length) + Games.Length) % Games.Length, x, CardY, focus, t, fade);
        }
        c.restore();
        Data(c);
        c.restore();
    }

    private void Hero(Lienzo c, double t, int at, double part)
    {
        var game = Games[((at % Games.Length) + Games.Length) % Games.Length];
        var old = Games[(((at - 1) % Games.Length) + Games.Length) % Games.Length];
        double w = Right - Left, h = 392, k = Sm(Math.Min(1, part * Turn / .9));
        c.save(); c.translate(Left, 28); RoundPath(c, 0, 0, w, h, 28); c.clip();
        if (k < 1) old.Paint(c, w, h, t);
        c.save();
        if (k < 1) { c.beginPath(); c.moveTo(w * (1 - k) * 1.2 - 120, 0); c.lineTo(w * 1.4, 0); c.lineTo(w * 1.4, h); c.lineTo(w * (1 - k) * 1.2 - 220, h); c.closePath(); c.clip(); }
        game.Paint(c, w, h, t);
        c.restore();
        var shade = c.createLinearGradient(0, 0, w * .62, 0); shade.addColorStop(0, Lienzo.Rgba(15, 9, 28, .88)); shade.addColorStop(1, Lienzo.Rgba(15, 9, 28, 0));
        Rect(c, 0, 0, w * .62, h, shade);
        c.restore();

        string title = L.T(game.Title), tag = L.T(game.Tag).ToUpper(L.Culture);
        double x = Left + 46 + (1 - k) * 40;
        c.globalAlpha = k;
        Text(c, tag, 17, x, 206, game.Tint, "left"); Text(c, title, 62, x, 258, Ink, "left", 700);
        Round(c, x, 316, 152, 54, 27, Coral); Poly(c, [x + 32, 332, x + 32, 354, x + 50, 343], "#1b1230"); Text(c, L.T("Jugar"), 21, x + 62, 344, "#1b1230", "left", 80);
        c.globalAlpha = 1;
        for (int i = 0; i < Games.Length; i++)
        {
            bool on = i == ((at % Games.Length) + Games.Length) % Games.Length;
            Round(c, Right - 210 + i * 22, 392, on ? 18 : 8, 8, 4, on ? Coral : Lienzo.Rgba(255, 255, 255, .4));
        }
    }

    private void Card(Lienzo c, int i, double x, double y, double focus, double t, double alpha)
    {
        double z = 1 + focus * .075;
        c.save(); c.translate(x + CardW / 2, y + CardH / 2); c.scale(z, z); c.translate(-CardW / 2, -CardH / 2);
        if (focus > .02)
        {
            Glow(c, CardW / 2, CardH / 2, 210, Lienzo.Rgba(255, 127, 102), .38 * focus);
            Round(c, -5, -5, CardW + 10, CardH + 10, 20, Lienzo.Rgba(255, 127, 102, Math.Min(1, focus * 2) * alpha));
        }
        c.save();
        if (focus > .5) { RoundPath(c, 0, 0, CardW, CardH, 16); c.clip(); Cover(c, i, t); }   // solo la elegida se mueve
        else _calcos.Draw(c, "tapa" + i, CardW, CardH, 0, 0, _k, q => { q.save(); RoundPath(q, 0, 0, CardW, CardH, 16); q.clip(); Cover(q, i, 3 + i); q.restore(); }, alpha: alpha);
        c.restore();
        c.restore();
    }

    private static void Cover(Lienzo c, int i, double t)
    {
        Games[i].Paint(c, CardW, CardH, t);
        var g = c.createLinearGradient(0, CardH * .62, 0, CardH); g.addColorStop(0, Lienzo.Rgba(10, 6, 20, 0)); g.addColorStop(1, Lienzo.Rgba(10, 6, 20, .85));
        Rect(c, 0, CardH * .62, CardW, CardH * .38, g);
        Text(c, L.T(Games[i].Title), 17, CardW / 2, CardH - 22, Ink, "center", CardW - 18);
    }

    /// <summary>Al pie, el estado real de la PC.</summary>
    private void Data(Lienzo c)
    {
        (string Name, double? Value, double? Temp)[] all =
            [(L.T("Procesador"), _load.Cpu, _load.CpuTempC), (L.T("Memoria"), _load.Ram, null), (L.T("Gráficos"), _load.Gpu, _load.GpuTempC), (L.T("Disco"), _load.Disk, null)];
        double w = (Right - Left + 8) / 4;
        for (int i = 0; i < 4; i++)
        {
            double x = Left + 16 + i * w, bar = w - 40;
            var (name, value, temp) = all[i];
            Text(c, name, 17, x, 796, Dim, "left", bar * .6);
            Text(c, value is { } v ? L.F("{0} %", (int)Math.Floor(v * 100 + .5)) : L.T("n/d"), 25, x + bar, 795, Ink, "right");
            Round(c, x, 818, bar, 10, 5, Lienzo.Rgba(255, 255, 255, .12));
            if (value is { } u && u > .005) Round(c, x, 818, Math.Max(10, bar * Clamp(u, 0, 1)), 10, 5, u > .85 ? "#ffc65c" : Coral);
            if (temp is { } g) Text(c, $"{(int)Math.Floor(g + .5)} °C", 16, x, 850, Dim, "left");
        }
    }

    // ---------- piezas ----------

    private static void Text(Lienzo c, string s, double size, double x, double y, Estilo color, string align, double max = double.MaxValue)
    {
        c.font = FormattableString.Invariant($"600 {size}px {Font}");
        double width = c.measureText(s);
        if (width > max) c.font = FormattableString.Invariant($"600 {size * max / width}px {Font}");
        c.textAlign = align; c.textBaseline = "middle"; c.fillStyle = color; c.fillText(s, x, y);
    }

    private static void Icon(Lienzo c, int i, double x, double y, string color)
    {
        c.strokeStyle = color; c.fillStyle = color; c.lineWidth = 3; c.lineJoin = "round"; c.lineCap = "round"; c.beginPath();
        switch (i)
        {
            case 0: c.moveTo(x - 11, y + 1); c.lineTo(x, y - 10); c.lineTo(x + 11, y + 1); c.moveTo(x - 7, y - 1); c.lineTo(x - 7, y + 10); c.lineTo(x + 7, y + 10); c.lineTo(x + 7, y - 1); break;
            case 1: c.rect(x - 10, y - 10, 8, 20); c.rect(x + 2, y - 10, 8, 20); break;
            case 2: c.arc(x - 2, y - 2, 8, 0, Math.Tau); c.moveTo(x + 5, y + 5); c.lineTo(x + 11, y + 11); break;
            case 3: c.arc(x, y, 10, 0, Math.Tau); c.moveTo(x, y - 6); c.lineTo(x, y); c.lineTo(x + 5, y + 3); break;
            case 4: c.moveTo(x - 10, y + 9); c.lineTo(x - 10, y + 1); c.moveTo(x - 3, y + 9); c.lineTo(x - 3, y - 9); c.moveTo(x + 4, y + 9); c.lineTo(x + 4, y - 3); c.moveTo(x + 11, y + 9); c.lineTo(x + 11, y - 6); break;
            default: c.moveTo(x - 10, y - 7); c.lineTo(x + 10, y - 7); c.moveTo(x - 10, y); c.lineTo(x + 10, y); c.moveTo(x - 10, y + 7); c.lineTo(x + 3, y + 7); break;
        }
        c.stroke(); c.lineCap = "butt";
    }

    private static void Round(Lienzo c, double x, double y, double w, double h, double r, Estilo f) { RoundPath(c, x, y, w, h, r); c.fillStyle = f; c.fill(); }

    private static void RoundPath(Lienzo c, double x, double y, double w, double h, double r)
    {
        r = Math.Min(r, Math.Min(w, h) / 2);
        c.beginPath(); c.moveTo(x + r, y);
        c.lineTo(x + w - r, y); c.quadraticCurveTo(x + w, y, x + w, y + r); c.lineTo(x + w, y + h - r); c.quadraticCurveTo(x + w, y + h, x + w - r, y + h);
        c.lineTo(x + r, y + h); c.quadraticCurveTo(x, y + h, x, y + h - r); c.lineTo(x, y + r); c.quadraticCurveTo(x, y, x + r, y); c.closePath();
    }
}
