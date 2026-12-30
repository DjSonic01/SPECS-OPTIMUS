using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Specs.Controls;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // una excepción sin atrapar abre winedbg y deja la corrida colgada
        try { return Run(args); }
        catch (Exception ex) { Console.WriteLine(ex); return 1; }
    }

    private static int Run(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        // Wine no deja cambiar la codificación de la consola: se escribe UTF-8 directo
        Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
        _ = new Application();   // registra pack:// (fuentes incluidas)
        SceneCatalog.Scenes["demo"] = () => new DemoScene();
        if (args is ["bench"]) { Bench(); return 0; }
        // --carga 0.9: uso y temperatura con los que se dibujan las escenas que reaccionan a la PC
        var load = SceneLoad.Example;
        if (Array.IndexOf(args, "--carga") is var at and >= 0 && at + 1 < args.Length)
        {
            double x = double.Parse(args[at + 1]);
            load = new SceneLoad(x, x, .3 + .6 * x, x, x * .6, 38 + 52 * x, 40 + 45 * x);
            args = args[..at].Concat(args[(at + 2)..]).ToArray();
        }
        if (args.Length < 5 || SceneCatalog.Create(args[0]) is not { } scene)
        {
            Console.WriteLine($"uso: escenas <clave> <ancho> <alto> <salida.png> <t1> [t2 …] [--carga 0.9]  |  escenas bench\nclaves: {string.Join(", ", SceneCatalog.Scenes.Keys)}");
            return 1;
        }
        double w = double.Parse(args[1]), h = double.Parse(args[2]);
        var times = args[4..].Select(double.Parse).ToArray();
        var lienzo = new Lienzo();
        (scene as ILoadScene)?.SetLoad(load);

        // capa fija
        var stillMs = new double[6];
        RenderTargetBitmap still = Bitmap(w, h);
        for (int i = 0; i < stillMs.Length; i++)
        {
            var sw = Stopwatch.StartNew();
            scene.Resize(w, h);
            still = Bitmap(w, h);
            still.Render(Visual(lienzo, c => scene.Still(c, w, h)));
            stillMs[i] = sw.Elapsed.TotalMilliseconds;
        }
        still.Freeze();

        // imagen: un cuadro por instante, en 2 columnas
        int cols = times.Length > 1 ? 2 : 1, rows = (times.Length + cols - 1) / cols;
        const int gap = 4;
        var sheet = new DrawingVisual();
        using (var dc = sheet.RenderOpen())
        {
            dc.DrawRectangle(Brushes.Gray, null, new Rect(0, 0, cols * (w + gap) - gap, rows * (h + gap) - gap));
            for (int i = 0; i < times.Length; i++)
            {
                var frame = Bitmap(w, h);
                frame.Render(Visual(lienzo, null, still));
                frame.Render(Visual(lienzo, c => scene.Draw(c, w, h, times[i])));
                dc.DrawImage(frame, new Rect(i % cols * (w + gap), i / cols * (h + gap), w, h));
            }
        }
        var png = Bitmap(cols * (w + gap) - gap, rows * (h + gap) - gap);
        png.Render(sheet);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(png));
        using (var f = File.Create(args[3])) enc.Save(f);

        // tiempos de la capa móvil
        var target = Bitmap(w, h);
        var build = Measure(200, i => Visual(lienzo, c => scene.Draw(c, w, h, 4 + i * .05)));
        var render = Measure(200, i => { target.Clear(); target.Render(Visual(lienzo, c => scene.Draw(c, w, h, 4 + i * .05))); });
        Console.WriteLine($"Still: {stillMs.Skip(1).Average():0.0} ms (primera vez {stillMs[0]:0.0})");
        Console.WriteLine($"Draw, solo DrawingVisual:        promedio {build.Avg:0.00} ms, máximo {build.Max:0.00}");
        Console.WriteLine($"Draw, con RenderTargetBitmap:    promedio {render.Avg:0.00} ms, máximo {render.Max:0.00}");
        return 0;
    }

    private static RenderTargetBitmap Bitmap(double w, double h) => new((int)Math.Ceiling(w), (int)Math.Ceiling(h), 96, 96, PixelFormats.Pbgra32);

    private static DrawingVisual Visual(Lienzo lienzo, Action<Lienzo>? paint, ImageSource? image = null)
    {
        var v = new DrawingVisual();
        using var dc = v.RenderOpen();
        if (image is not null) dc.DrawImage(image, new Rect(0, 0, image.Width, image.Height));
        if (paint is not null) using (lienzo.Begin(dc)) paint(lienzo);
        return v;
    }

    private static (double Avg, double Max) Measure(int n, Action<int> run)
    {
        for (int i = 0; i < 5; i++) run(i);   // calentamiento
        double sum = 0, max = 0;
        for (int i = 0; i < n; i++)
        {
            long t0 = Stopwatch.GetTimestamp();
            run(i);
            double ms = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
            sum += ms; max = Math.Max(max, ms);
        }
        return (sum / n, max);
    }

    /// <summary>Cuánto cuesta cada operación: 1000 por cuadro, armando el DrawingVisual y pintándolo.</summary>
    private static void Bench()
    {
        var lienzo = new Lienzo();
        var target = Bitmap(1366, 768);
        var shape = new Trazado();
        void Poly(Action<double, double> move, Action<double, double> line)
        {
            move(0, 0);
            for (int k = 1; k < 20; k++) line(12 * Math.Cos(k * .314), 12 * Math.Sin(k * .314));
        }
        Poly(shape.moveTo, shape.lineTo);
        Degradado? grad = null;

        void Run(string name, Action<Lienzo, double, double> one)
        {
            void Frame(Lienzo c) { for (int i = 0; i < 1000; i++) one(c, 20 + i % 50 * 26, 20 + i / 50 * 36); }
            var a = Measure(50, _ => Visual(lienzo, Frame));
            var b = Measure(50, _ => { target.Clear(); target.Render(Visual(lienzo, Frame)); });
            Console.WriteLine($"{name,-34} {a.Avg,6:0.00} ms armar   {b.Avg,6:0.00} ms con pintado   (cada 1000)");
        }

        Run("fillRect liso", (c, x, y) => { c.fillStyle = "#fc4"; c.fillRect(x, y, 16, 16); });
        Run("elipse (beginPath+ellipse+fill)", (c, x, y) => { c.fillStyle = "#fc4"; c.beginPath(); c.ellipse(x, y, 10, 8, 0, 0, Math.PI * 2); c.fill(); });
        Run("polígono de 20 puntos", (c, x, y) => { c.fillStyle = "#fc4"; c.beginPath(); Poly((a, b) => c.moveTo(x + a, y + b), (a, b) => c.lineTo(x + a, y + b)); c.fill(); });
        Run("el mismo, Trazado precreado", (c, x, y) => { c.fillStyle = "#fc4"; c.save(); c.translate(x, y); c.fill(shape); c.restore(); });
        Run("borde de 3 puntos", (c, x, y) => { c.strokeStyle = "#fc4"; c.beginPath(); c.moveTo(x, y); c.lineTo(x + 8, y + 12); c.lineTo(x + 16, y); c.stroke(); });
        Run("fillRect con degradado guardado", (c, x, y) =>
        {
            if (grad is null) { grad = c.createLinearGradient(0, 0, 0, 16); grad.addColorStop(0, "#fc4"); grad.addColorStop(1, "#04c"); }
            c.save(); c.translate(x, y); c.fillStyle = grad; c.fillRect(0, 0, 16, 16); c.restore();
        });
        Run("fillRect con degradado nuevo", (c, x, y) =>
        {
            var g = c.createLinearGradient(x, y, x, y + 16); g.addColorStop(0, "#fc4"); g.addColorStop(1, "#04c");
            c.fillStyle = g; c.fillRect(x, y, 16, 16);
        });
        Run("fillText", (c, x, y) => { c.fillStyle = "#fff"; c.font = "14px Righteous"; c.fillText("Obelisco", x, y); });
    }
}
