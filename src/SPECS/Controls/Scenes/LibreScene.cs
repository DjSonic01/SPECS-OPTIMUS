using System.Globalization;
using Specs.Core;
using static Specs.Controls.Boceto;

namespace Specs.Controls;

/// <summary>
/// Escritorio Libre: ventanas en mosaico y terminales de texto. Todo lo que se lee es de esta PC (o una orden real
/// del programa): lo que no se sabe dice «n/d».
/// </summary>
internal sealed class LibreScene : ILoadScene
{
    private const string F = "#e6e1f2", D = "#8c86a3", O = "#ff9e64", G = "#a6e36e",
        Bl = "#6fb7ff", M = "#d493ff", Y = "#f7d25c", Red = "#ff6f7d", Cy = "#5fe0d0";

    private const double Gap = 9;
    // mosaico: cuatro ventanas; cada 36 s entra una quinta y todo se reacomoda (x, y, ancho, alto)
    private static readonly double[][] L0 = [[0, 0, .54, .56], [.54, 0, .46, .36], [.54, .36, .46, .64], [0, .56, .54, .44], [1.02, .62, .3, .38]];
    private static readonly double[][] L1 = [[0, 0, .40, .50], [.40, 0, .60, .30], [.70, .30, .30, .70], [0, .50, .40, .50], [.40, .30, .30, .70]];

    // logo propio en caracteres: un velocímetro
    private static readonly string[] Logo = ["      .-\"\"\"\"\"\"-.      ", "   .-'  .    .  '-.   ", "  /  .    /\\    .  \\  ", " |  .    /  \\    .  | ", " | .    / /\\ \\    . | ", " |     ( (()) )     | ", "  \\     \\____/     /  ", "   '-._ OPTIMUS _.-'   ", "       `------`       "];
    private static readonly string[] LogoColors = [O, O, Y, Y, G, Cy, Bl, M, M];
    private static readonly string[] Swatches = [Red, O, Y, G, Cy, Bl, M, F];

    private double W, H, S;
    private SceneLoad _load = SceneLoad.Empty;
    // lecturas propias: el uso del procesador (4 por segundo) y el registro
    private readonly double[] _hist = new double[400];
    private int _histCount;
    private long _histTick = long.MinValue, _logTick = long.MinValue;
    private readonly List<(string Time, bool Warn, string Text)> _log = new();
    private int _logNext;
    private string _disk = "n/d";
    private string _f11 = "", _f12 = "", _f12b = "", _f13 = "", _f13b = "";

    // textos en el idioma elegido (se arman con cada tamaño)
    private string[] _facts = [];
    private (string Command, string Text)[] _commands = [];
    private string _user = "";

    public void SetLoad(in SceneLoad load) => _load = load;

    public void Resize(double w, double h)
    {
        W = w; H = h; S = h / 768;
        _f11 = Font(11.5, true); _f12 = Font(12, false); _f12b = Font(12, true); _f13 = Font(13, false); _f13b = Font(13, true);

        _user = L.T("tu@equipo");
        _facts = [L.T("Sistema"), L.T("Procesador"), L.T("Memoria"), L.T("Gráficos"), L.T("Disco"), L.T("Encendido"), L.T("Temperatura")];
        _commands =
        [
            ("--energia-ahora apagar", L.T("apaga con aviso previo")),
            ("--energia-ahora reiniciar", L.T("reinicia con aviso previo")),
            ("--energia-ahora suspender", L.T("suspende la PC")),
            ("--energia-ahora bloquear", L.T("bloquea la sesión")),
            ("--energia-cancelar", L.T("cancela lo programado")),
            ("--aviso 120", L.T("segundos de aviso")),
        ];
        _disk = DiskFree();
    }

    private static string DiskFree()
    {
        try
        {
            var root = System.IO.Path.GetPathRoot(Environment.SystemDirectory);
            if (string.IsNullOrEmpty(root)) return "n/d";
            var d = new System.IO.DriveInfo(root);
            return L.F("{0:0} GB libres en {1}", d.AvailableFreeSpace / 1073741824.0, root.TrimEnd('\\'));
        }
        catch { return "n/d"; }
    }

    private static readonly string System0 =
        (Environment.OSVersion.Version is { Major: >= 10 } v ? v.Build >= 22000 ? "Windows 11" : "Windows 10" : "Windows")
        + (Environment.Is64BitOperatingSystem ? " · 64 bits" : " · 32 bits");

    private static string Uptime()
    {
        var up = TimeSpan.FromMilliseconds(Environment.TickCount64);
        return up.Days > 0 ? $"{up.Days} d {up.Hours} h {up.Minutes} min" : $"{up.Hours} h {up.Minutes} min";
    }

    private static string Part(double? v) => v is { } p ? $"{Math.Floor(p * 100 + .5):0} %" : "n/d";
    private static string Degrees(double? v) => v is { } d ? $"{Math.Floor(d + .5):0} °C" : "n/d";

    /// <summary>Anota las lecturas de verdad. La miniatura no tiene historia: se arma una de muestra.</summary>
    private void Record()
    {
        if (_load == SceneLoad.Example)
        {
            if (_histCount > 0) return;
            var R = new Rng(8);
            for (int i = 0; i < _hist.Length; i++) _hist[i] = .08 + _load.Cpu * .75 + .25 * Math.Sin(i * .21) * Math.Sin(i * .073 + 1) + R.Next(-.08, .08);
            _histCount = _hist.Length;
            for (int i = 0; i < 24; i++) Note($"10:{i * 2 / 60:00}:{i * 2 % 60:00}");
            return;
        }
        long now = Environment.TickCount64;
        if (now - _histTick >= 250 || _histTick == long.MinValue)
        {
            _histTick = now;
            _hist[_histCount++ % _hist.Length] = _load.Cpu;
        }
        if (now - _logTick >= 3000 || _logTick == long.MinValue) { _logTick = now; Note(DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture)); }
    }

    /// <summary>Una línea del registro: las lecturas van pasando de a una; se saltea lo que no se puede leer.</summary>
    private void Note(string time)
    {
        for (int i = 0; i < 6; i++)
        {
            var (name, value, warn) = (_logNext++ % 6) switch
            {
                0 => (L.T("procesador"), Part(_load.Cpu), _load.Cpu > .85),
                1 => (L.T("memoria"), Part(_load.Ram), _load.Ram > .85),
                2 => (L.T("temperatura"), Degrees(_load.CpuTempC), _load.CpuTempC > 85),
                3 => (L.T("gráficos"), Part(_load.Gpu), _load.Gpu > .95),
                4 => (L.T("disco"), Part(_load.Disk), _load.Disk > .9),
                _ => (L.T("temperatura de la placa de video"), Degrees(_load.GpuTempC), _load.GpuTempC > 85),
            };
            if (value == "n/d") continue;
            _log.Add((time, warn, $"{name}: {value}"));
            break;
        }
        if (_log.Count > 60) _log.RemoveRange(0, _log.Count - 60);
    }

    private string Font(double size, bool bold)
        => string.Create(CultureInfo.InvariantCulture, $"{(bold ? 700 : 500)} {size * S}px 'JetBrains Mono', Consolas, monospace");

    private static void Text(Lienzo c, string s, double x, double y, Estilo f) { c.fillStyle = f; c.fillGlyphs(s, x, y); }

    public void Still(Lienzo c, double w, double h)
    {
        c.fillStyle = Vg(c, 0, H, "#2b2140", "#1f2140", "#16202f"); c.fillRect(0, 0, W, H);
        // fondo: curvas de nivel
        c.lineWidth = 1.3 * S;
        for (int j = 0; j < 26; j++)
        {
            c.strokeStyle = j % 5 == 0 ? "rgba(255,158,100,.3)" : "rgba(150,140,220,.13)";
            c.beginPath();
            for (double x = -10; x <= W + 10; x += 12 * S)
            {
                double u = x / W, y = H * (-.05 + j * .045) + Math.Sin(u * 6 + j * .35) * 34 * S * (1 + j * .03) + Math.Sin(u * 13 + j * .8) * 13 * S;
                if (x < 0) c.moveTo(x, y); else c.lineTo(x, y);
            }
            c.stroke();
        }
    }

    // ---------- ventanas ----------

    private readonly record struct Box(double X, double Y, double W, double H);

    private Box Window(int i, double k)
    {
        double x0 = 14 * S, y0 = 74 * S, w = W - 28 * S, h = H - y0 - 40 * S;
        double x = Lerp(L0[i][0], L1[i][0], k), y = Lerp(L0[i][1], L1[i][1], k), a = Lerp(L0[i][2], L1[i][2], k), b = Lerp(L0[i][3], L1[i][3], k);
        return new Box(x0 + x * w + Gap * S / 2, y0 + y * h + Gap * S / 2, a * w - Gap * S, b * h - Gap * S);
    }

    private void Frame(Lienzo c, Box r, string title, bool active)
    {
        var (x, y, w, h) = r;
        double q = 7 * S;
        // por partes: sin placa de video, un trazado grande cuesta según toda el área que abarca
        double x0 = Math.Round(x), x1 = Math.Round(x + w), y0 = Math.Round(y), y1 = Math.Round(y + h), qi = Math.Round(q);
        c.fillStyle = "#14131c";
        c.fillRect(x0 + qi, y0, x1 - x0 - 2 * qi, qi);
        c.fillRect(x0, y0 + qi, x1 - x0, y1 - y0 - 2 * qi);
        c.fillRect(x0 + qi, y1 - qi, x1 - x0 - 2 * qi, qi);
        c.strokeStyle = active ? O : "rgba(140,134,163,.45)"; c.lineWidth = (active ? 2.2 : 1.2) * S;
        Corner(c, x0 + qi, y0 + qi, qi, Math.PI);
        Corner(c, x1 - qi, y0 + qi, qi, Math.PI * 1.5);
        Corner(c, x1 - qi, y1 - qi, qi, 0);
        Corner(c, x0 + qi, y1 - qi, qi, Math.PI / 2);
        c.strokeLine(x0 + qi, y0, x1 - qi, y0); c.strokeLine(x1, y0 + qi, x1, y1 - qi);
        c.strokeLine(x0 + qi, y1, x1 - qi, y1); c.strokeLine(x0, y0 + qi, x0, y1 - qi);
        c.font = _f11; c.textAlign = "left"; c.textBaseline = "middle";
        double tw = c.measureText(title) + 16 * S;
        Rect(c, x + 14 * S, y - 8 * S, tw, 16 * S, active ? O : "#4a4560");
        Text(c, title, x + 22 * S, y + .5 * S, active ? "#1c1b26" : F);
    }

    /// <summary>Esquina redondeada: relleno y borde del cuarto de vuelta.</summary>
    private static void Corner(Lienzo c, double cx, double cy, double r, double from)
    {
        c.beginPath(); c.moveTo(cx, cy); c.arc(cx, cy, r, from, from + Math.PI / 2); c.closePath(); c.fill();
        c.beginPath(); c.arc(cx, cy, r, from, from + Math.PI / 2); c.stroke();
    }

    /// <summary>Recorte al interior de la ventana; devuelve el área donde se escribe.</summary>
    private Box Inside(Lienzo c, Box r)
    {
        c.save(); c.beginPath(); c.rect(r.X + 4 * S, r.Y + 9 * S, r.W - 8 * S, r.H - 14 * S); c.clip();
        c.globalAlpha = .6;   // el programa va encima: el texto del fondo no compite con el suyo
        return new Box(r.X + 16 * S, r.Y + 26 * S, r.W - 32 * S, r.H - 36 * S);
    }

    private void Prompt(Lienzo c, double x, double y, string command, int n, double t)
    {
        c.font = _f13b; c.textBaseline = "alphabetic";
        Text(c, _user, x, y, G);
        double q = x + c.measureText(_user);
        Text(c, " ~ $ ", q, y, Bl);
        q += c.measureText(" ~ $ ");
        c.font = _f13;
        string s = n >= command.Length ? command : command[..n];
        Text(c, s, q, y, F);
        if ((int)Math.Floor(t * 2) % 2 != 0) Rect(c, q + c.measureText(s) + 2 * S, y - 11 * S, 8 * S, 14 * S, O);
    }

    public void Draw(Lienzo c, double w, double h, double t)
    {
        Record();
        double e = t % 36 - 26, k = e < 0 ? 0 : e < 1 ? Sm(e) : e < 8.6 ? 1 : 1 - Sm((e - 8.6) / 1);

        // 0: ficha del equipo
        var r = Window(0, k);
        Frame(c, r, L.T("sistema"), e < 0 && t % 18 < 9);
        Facts(c, Inside(c, r), t); c.restore();
        // 1: historial del procesador en caracteres de bloque
        r = Window(1, k);
        Frame(c, r, L.T("procesador"), false);
        History(c, Inside(c, r)); c.restore();
        // 2: uso de cada componente y órdenes del programa
        r = Window(2, k);
        Frame(c, r, L.T("uso y órdenes"), e < 0 && t % 18 >= 9);
        Usage(c, Inside(c, r)); c.restore();
        // 3: registro que avanza
        r = Window(3, k);
        Frame(c, r, L.T("registro"), false);
        LogLines(c, Inside(c, r)); c.restore();
        // 4: terminal nueva que escribe sola
        if (k > .01)
        {
            r = Window(4, k);
            Frame(c, r, L.T("terminal"), true);
            Terminal(c, Inside(c, r), e, t); c.restore();
        }
    }

    private void Facts(Lienzo c, Box b, double t)
    {
        var (x, y, ww, _) = b;
        Prompt(c, x, y, "resumen", 99, 0);
        c.font = _f13b;
        bool narrow = ww < 470 * S;
        if (!narrow)
            for (int i = 0; i < Logo.Length; i++) Text(c, Logo[i], x, y + (32 + i * 17.5) * S, LogoColors[i]);
        double lx = narrow ? x : x + 212 * S;
        for (int i = 0; i < _facts.Length; i++)
        {
            double yy = y + (34 + i * 20) * S;
            string label = _facts[i], value = i switch
            {
                0 => System0, 1 => L.F("{0} hilos · {1}", Environment.ProcessorCount, Part(_load.Cpu)),
                2 => _load.Ram is { } ram ? L.F("{0:0} % en uso", ram * 100) : "n/d",
                3 => Part(_load.Gpu), 4 => _disk, 5 => Uptime(), _ => Degrees(_load.CpuTempC),
            };
            c.font = _f13b; Text(c, label, lx, yy, O);
            c.font = _f13; Text(c, value, lx + 104 * S, yy, i == 6 && _load.Temp > .75 ? Red : F);
        }
        for (int i = 0; i < Swatches.Length; i++) Rect(c, lx + i * 22 * S, y + 176 * S, 22 * S, 13 * S, Swatches[i]);
        Prompt(c, x, y + 222 * S, "", 0, t);
    }

    private void History(Lienzo c, Box b)
    {
        var (x, y, ww, hh) = b;
        int n = (int)Math.Floor(ww / (9 * S)) - 4;
        double bh = hh - 14 * S;
        c.font = _f12;
        Text(c, "100", x, y, D);
        Text(c, Part(_load.Cpu), x + ww - 40 * S, y, O);
        for (int i = 0; i < n; i++)
        {
            int at = _histCount - n + i;   // las más nuevas a la derecha; lo que todavía no pasó queda vacío
            if (at < Math.Max(0, _histCount - _hist.Length)) continue;
            double v = Clamp(_hist[at % _hist.Length], .03, 1);
            // la columna va en tres tramos de color; las ranuras entre bloques se pintan después, de una vez
            double top = Math.Ceiling(v * bh / (6 * S)) * 6 * S, half = (Math.Floor(bh / (12 * S)) + 1) * 6 * S, high = (Math.Floor(bh / (8 * S)) + 1) * 6 * S;
            double cx = x + (30 + i * 9) * S;
            Rect(c, cx, y + bh - Math.Min(top, half), 7 * S, Math.Min(top, half), Cy);
            if (top > half) Rect(c, cx, y + bh - Math.Min(top, high), 7 * S, Math.Min(top, high) - half, Y);
            if (top > high) Rect(c, cx, y + bh - top, 7 * S, top - high, Red);
        }
        for (double slot = y + bh - 6 * S; slot > y + bh - Math.Ceiling(bh / (6 * S)) * 6 * S; slot -= 6 * S)
            Rect(c, x + 30 * S, slot, n * 9 * S, 1.6 * S, "#14131c");
    }

    private void Usage(Lienzo c, Box b)
    {
        var (x, y, ww, _) = b;
        double m = Math.Min(ww, 560 * S), label = 96 * S;
        int n = (int)Math.Floor((m - label - 66 * S) / (8 * S));
        for (int i = 0; i < 4; i++)
        {
            double cy = y + i * 19 * S;
            double? value = i switch { 0 => _load.Cpu, 1 => _load.Ram, 2 => _load.Gpu, _ => _load.Disk };
            c.font = _f12b;
            Text(c, _facts[i + 1], x, cy, Bl);
            Text(c, "[", x + label, cy, F);
            Text(c, "]", x + label + (12 + n * 8) * S, cy, F);
            for (int j = 0; j < n * (value ?? 0); j++) Rect(c, x + label + (10 + j * 8) * S, cy - 9 * S, 5.4 * S, 10 * S, j > n * .75 ? Red : j > n * .5 ? Y : G);
            c.font = _f12;
            Text(c, Part(value), x + label + (24 + n * 8) * S, cy, D);
        }
        double y2 = y + 88 * S, half = 212 * S;
        Rect(c, x - 6 * S, y2 - 14 * S, ww + 12 * S, 20 * S, "#3a3550");
        bool wide = ww >= 400 * S;   // en una ventana angosta va solo la orden
        c.font = _f12b;
        Text(c, L.T("ORDEN"), x, y2, F);
        if (wide) Text(c, L.T("QUÉ HACE"), x + half, y2, F);
        c.font = _f13;
        for (int i = 0; i < _commands.Length; i++)
        {
            double yy = y2 + (22 + i * 20) * S;
            Text(c, _commands[i].Command, x, yy, i == 0 ? O : F);
            if (wide) Text(c, _commands[i].Text, x + half, yy, G);
        }
    }

    private void LogLines(Lienzo c, Box b)
    {
        var (x, y, _, hh) = b;
        int n = Math.Min((int)Math.Floor(hh / (20 * S)), _log.Count);
        c.font = _f13;
        string ok = L.T("ok"), warning = L.T("aviso");
        for (int i = 0; i < n; i++)
        {
            var (time, warn, text) = _log[_log.Count - n + i];
            double yy = y + i * 20 * S;
            Text(c, time, x, yy, D);
            Text(c, warn ? warning : ok, x + 80 * S, yy, warn ? Y : G);
            Text(c, text, x + 134 * S, yy, i == n - 1 ? F : "#bdb7cf");
        }
    }

    private void Terminal(Lienzo c, Box b, double e, double t)
    {
        var (x, y, _, _) = b;
        int q = (int)Math.Floor((e - 1) * 13);
        Prompt(c, x, y, "medir --todo", Math.Clamp(q, 0, 12), t);
        for (int i = 0; i < 6; i++)
        {
            if (q <= 20 + i * 8) continue;
            string text = i switch
            {
                0 => $"{L.T("procesador"),-14}{Part(_load.Cpu)}", 1 => $"{L.T("memoria"),-14}{Part(_load.Ram)}", 2 => $"{L.T("gráficos"),-14}{Part(_load.Gpu)}",
                3 => $"{L.T("disco"),-14}{Part(_load.Disk)}", 4 => $"{L.T("temperatura"),-14}{Degrees(_load.CpuTempC)}", _ => L.T("listo"),
            };
            c.font = i == 5 ? _f13b : _f13;
            Text(c, text, x, y + (26 + i * 21) * S, i == 5 ? G : F);
        }
        double pr = Clamp((q - 14) / 48.0, 0, 1);
        Rect(c, x, y + 162 * S, 200 * S, 9 * S, "#3a3550");
        Rect(c, x, y + 162 * S, 200 * S * pr, 9 * S, O);
    }
}
