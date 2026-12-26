using System.Globalization;
using Specs.Controls;

/// <summary>Ejercita todo el Lienzo.</summary>
internal sealed class DemoScene : ISkinScene
{
    private const double TAU = Math.PI * 2;
    private readonly Trazado _star = new();
    private Degradado? _g, _glow;

    public void Resize(double w, double h)
    {
        _star.Clear();
        for (int i = 0; i < 10; i++)
        {
            double a = i * Math.PI / 5 - Math.PI / 2, r = i % 2 == 1 ? 17 : 40;
            if (i == 0) _star.moveTo(Math.Cos(a) * r, Math.Sin(a) * r); else _star.lineTo(Math.Cos(a) * r, Math.Sin(a) * r);
        }
        _star.closePath();
    }

    public void Still(Lienzo c, double w, double h)
    {
        var bg = c.createLinearGradient(0, 0, w, h);
        bg.addColorStop(0, "#102040"); bg.addColorStop(.5, "#37265a"); bg.addColorStop(1, "#0d3b36");
        c.fillStyle = bg; c.fillRect(0, 0, w, h);
        // radial concéntrico, con dos radios y con foco corrido
        var g = c.createRadialGradient(120, 120, 0, 120, 120, 100);
        g.addColorStop(0, "rgba(255,220,120,1)"); g.addColorStop(.4, "rgba(255,220,120,.42)"); g.addColorStop(1, "rgba(255,220,120,0)");
        c.fillStyle = g; c.fillRect(20, 20, 200, 200);
        g = c.createRadialGradient(340, 120, 40, 340, 120, 100);
        g.addColorStop(0, "#fff"); g.addColorStop(.5, "#f36"); g.addColorStop(1, "#036");
        c.fillStyle = g; c.fillRect(240, 20, 200, 200);
        g = c.createRadialGradient(530, 90, 0, 560, 120, 100);
        g.addColorStop(0, "#ffffff"); g.addColorStop(1, "#16508c");
        c.fillStyle = g; c.beginPath(); c.arc(560, 120, 100, 0, TAU); c.fill();
        g = c.createRadialGradient(760, 100, 25, 780, 120, 100);
        g.addColorStop(0, "#ff0"); g.addColorStop(1, "#630");
        c.fillStyle = g; c.fillRect(680, 20, 200, 200);
        // recorte
        c.save(); c.beginPath(); c.arc(990, 120, 90, 0, TAU); c.clip();
        for (int i = 0; i < 20; i++) { c.fillStyle = i % 2 == 1 ? "#e8c" : "#245"; c.fillRect(900 + i * 9, 20, 9, 200); }
        c.save(); c.beginPath(); c.rect(900, 120, 180, 100); c.clip(); c.fillStyle = "rgba(0,255,160,.5)"; c.fillRect(880, 0, 300, 300); c.restore();
        c.restore();
        c.fillStyle = "#8f8"; c.fillRect(1085, 20, 30, 30);
        // elipses rotadas y arcos en los dos sentidos
        for (int i = 0; i < 4; i++) { c.beginPath(); c.ellipse(1220, 120, 110, 35, i * Math.PI / 4, 0, TAU); c.strokeStyle = "rgba(120,200,255,.8)"; c.lineWidth = 3; c.stroke(); }
        c.lineWidth = 8;
        c.beginPath(); c.arc(80, 310, 55, .3, 4, false); c.strokeStyle = "#fc4"; c.stroke();
        c.beginPath(); c.arc(220, 310, 55, .3, 4, true); c.strokeStyle = "#4cf"; c.stroke();
        c.beginPath(); c.moveTo(300, 260); c.arc(360, 320, 55, -1, 1.5); c.closePath(); c.fillStyle = "#c4f"; c.fill();
        // regla nonzero
        c.beginPath(); c.rect(440, 260, 90, 90); c.rect(485, 300, 90, 90); c.fillStyle = "rgba(255,255,255,.5)"; c.fill();
        // puntas, uniones y guiones
        string[] caps = { "butt", "round", "square" };
        for (int i = 0; i < 3; i++) { c.lineCap = caps[i]; c.lineWidth = 14; c.strokeStyle = "#fff"; c.beginPath(); c.moveTo(620, 265 + i * 35); c.lineTo(720, 265 + i * 35); c.stroke(); }
        c.lineCap = "butt";
        string[] joins = { "miter", "round", "bevel" };
        for (int i = 0; i < 3; i++) { c.lineJoin = joins[i]; c.strokeStyle = "#fa8"; c.beginPath(); c.moveTo(750, 340 + i * 4); c.lineTo(790 + i * 55, 270); c.lineTo(830 + i * 55, 340); c.stroke(); }
        c.lineJoin = "miter";
        c.setLineDash(14, 6); c.lineWidth = 4; c.strokeStyle = "#9f9"; c.strokeRect(940, 260, 130, 100); c.setLineDash();
        // curvas
        c.beginPath(); c.moveTo(1110, 350); c.quadraticCurveTo(1150, 220, 1200, 320); c.bezierCurveTo(1230, 380, 1280, 220, 1340, 300);
        c.strokeStyle = "#ff8"; c.lineWidth = 5; c.stroke();
        // texto
        c.strokeStyle = "rgba(255,255,255,.35)"; c.lineWidth = 1;
        c.beginPath(); c.moveTo(0, 450); c.lineTo(w, 450); c.moveTo(683, 400); c.lineTo(683, 500); c.stroke();
        c.fillStyle = "#fff"; c.font = "34px 'Bebas Neue', sans-serif";
        string[] lines = { "alphabetic", "top", "middle", "bottom" };
        for (int i = 0; i < 4; i++) { c.textBaseline = lines[i]; c.fillText(lines[i] + " Ñá", 20 + i * 160, 450); }
        c.textBaseline = "middle"; c.textAlign = "center";
        c.font = "40px Monoton, Righteous, sans-serif"; c.lineJoin = "round"; c.lineWidth = 8; c.strokeStyle = "rgba(255,61,129,.7)";
        c.strokeText("TEATRO ÓPALO", 850, 450); c.fillStyle = "#fff3c8"; c.fillText("TEATRO ÓPALO", 850, 450);
        c.textAlign = "right"; c.font = "30px Righteous, sans-serif"; c.fillText("derecha", 683, 420);
        c.textAlign = "left"; c.fillText("izquierda", 683, 485);
        c.textAlign = "center"; c.fillText("ancho máximo apretado", 1150, 450, 200);
        var tg = c.createLinearGradient(1060, 0, 1260, 0); tg.addColorStop(0, "#0ff"); tg.addColorStop(1, "#f0f");
        c.fillStyle = tg; c.font = "44px 'Exo 2', sans-serif"; c.fillText("DEGRADADO", 1160, 500);
    }

    public void Draw(Lienzo c, double w, double h, double t)
    {
        // alfa anidado
        c.save(); c.globalAlpha = .5; c.fillStyle = "#f00"; c.fillRect(30, 530, 110, 110);
        c.save(); c.globalAlpha *= .5; c.fillStyle = "#0f0"; c.fillRect(80, 570, 110, 110); c.restore();
        c.fillStyle = "#00f"; c.fillRect(130, 610, 110, 110); c.globalAlpha = 7; c.fillRect(200, 530, 40, 40); c.restore();
        // transform, rotate y scale con degradado
        if (_g is null) { _g = c.createLinearGradient(-50, 0, 50, 0); _g.addColorStop(0, "#fd0"); _g.addColorStop(1, "#d04"); }
        c.save(); c.translate(340, 620); c.rotate(t * .3); c.fillStyle = _g; c.fillRect(-50, -50, 100, 100); c.restore();
        c.save(); c.translate(490, 620); c.transform(1, .25, -.4, 1, 0, 0); c.scale(1.2, .8); c.fillStyle = _g; c.fillRect(-50, -50, 100, 100);
        c.strokeStyle = "#fff"; c.lineWidth = 5; c.strokeRect(-50, -50, 100, 100); c.restore();
        // el trazado toma la matriz de cada punto
        c.beginPath(); c.moveTo(590, 560);
        c.save(); c.translate(650, 620); c.rotate(.6); c.lineTo(20, -60); c.arc(20, 0, 35, -1.5, 1.5); c.restore();
        c.lineTo(590, 690); c.closePath(); c.fillStyle = "#5ad"; c.fill(); c.lineWidth = 3; c.strokeStyle = "#fff"; c.stroke();
        // forma precreada, repetida
        for (int i = 0; i < 4; i++)
        {
            c.save(); c.translate(780 + i * 85, 620); c.rotate(t * .2 + i * .3); c.scale(1 - i * .15, 1 - i * .15);
            c.fillStyle = "#ffd25a"; c.fill(_star); c.lineWidth = 3; c.strokeStyle = "#fff"; c.stroke(_star); c.restore();
        }
        // halo de radio 1 escalado
        if (_glow is null) { _glow = c.createRadialGradient(0, 0, 0, 0, 0, 1); _glow.addColorStop(0, "rgba(90,209,255,1)"); _glow.addColorStop(1, "rgba(90,209,255,0)"); }
        c.save(); c.translate(1180, 620); c.scale(160, 70); c.globalAlpha = .8; c.fillStyle = _glow; c.fillRect(-1, -1, 2, 2); c.restore();
        for (int i = 0; i < 12; i++) { c.beginPath(); c.ellipse(1100 + i * 15, 710 + Math.Sin(t * 2 + i) * 10, 5, 8, 0, 0, TAU); c.fillStyle = "#fff"; c.fill(); }
        c.fillStyle = "#fff"; c.font = "16px Righteous, sans-serif"; c.fillText("t = " + t.ToString("0.00", CultureInfo.InvariantCulture), 30, 750);
    }
}
