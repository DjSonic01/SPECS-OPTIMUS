using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Specs.Services;
using Specs.ViewModels;

namespace Specs.Controls;

/// <summary>
/// Capa de fondo decorativa de los skins. Se dibuja detrás del contenido y no recibe clics.
/// "eq" = ecualizador animado + onda · "pixel" = cuadrícula arcade · "scan" = líneas CRT
/// "rgb" = brillos de color · "sunset" = sol poniente con palmeras · "eqled" = vúmetro LED verde/amarillo/rojo
/// "w98" = escritorio clásico con protector de pantalla de polígonos.
/// Las claves de <see cref="SceneCatalog"/> son escenas animadas en dos capas (fija en caché y móvil).
/// </summary>
public sealed class SkinBackdrop : FrameworkElement
{
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render);
    /// <summary>Tiempo entre cuadros, y cuándo empezó el último.</summary>
    private double _period = 90;
    private long _frameAt;
    private bool _moving;
    private readonly Random _rnd = new(7);
    private readonly AeroScenes _aero = new();   // Clásico XP y Frutiger Aero
    private readonly NeonDeepScenes _deep = new();   // variantes de DJ Neón y skins submarinas
    private double[] _bars = Array.Empty<double>();
    private double[] _targets = Array.Empty<double>();
    private double _phase;
    private Window? _window;

    /// <summary>false (modo seguro) = sin animaciones: cada skin muestra un solo cuadro fijo.</summary>
    internal static bool AnimationsAllowed { get; set; } = true;

    /// <summary>Lo elegido en Apariencia; si no se eligió, «Mostrar animaciones en Windows».</summary>
    internal static bool CanAnimate => AnimationsAllowed && (ForceAnimation || (Specs.Core.AppSettings.Current.AnimateSkins ?? SystemParameters.ClientAreaAnimation));

    /// <summary>El medidor de consumo anima aunque las animaciones estén apagadas.</summary>
    internal static bool ForceAnimation { get; set; }

    /// <summary>¿La decoración tiene algo en movimiento? (los bordes de colores de «rgb» los mueve el tema)</summary>
    internal static bool Animates(string deco) => deco == "rgb" || SceneCatalog.Scenes.ContainsKey(deco) || MovesBackdrop(deco);

    private static bool MovesBackdrop(string deco)
        => deco is "eq" or "eqled" or "w98" or "xp" or "aerowater" or "aeronature" or "aeroaurora" || NeonDeepScenes.Handles(deco);

    public SkinBackdrop()
    {
        IsHitTestVisible = false;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        ClipToBounds = true;
        _timer.Tick += (_, _) =>
        {
            // El cuadro siguiente se pide recién cuando el resto del programa tuvo su turno: en un equipo que no llega a
            // dibujar a tiempo, la animación pierde cuadros en vez de frenar la carga de datos y los avisos.
            _timer.Stop();
            _frameAt = Environment.TickCount64;
            Dispatcher.BeginInvoke(Next, DispatcherPriority.Background);
            if (_scene is not null)
            {
                // tiempo real, con tope para que la escena no salte al volver de estar detenida
                double dt = Math.Min(_clock.Elapsed.TotalSeconds, 0.1);
                _t += dt;
                _clock.Restart();
                if (_live is not null) SmoothLoad(dt);
                InvalidateVisual();
                return;
            }
            switch (Deco)
            {
                case "eqled": StepLed(); break;
                case "w98": StepPolys(); break;
                case "xp" or "aerowater" or "aeronature" or "aeroaurora": _aero.Step(Deco, ActualWidth, ActualHeight); break;
                case var d when NeonDeepScenes.Handles(d): _deep.Step(d, ActualWidth, ActualHeight); break;
                default: Step(); break;
            }
            InvalidateVisual();
        };
        _resizeDelay.Tick += (_, _) => { _resizeDelay.Stop(); _rebuild = true; InvalidateVisual(); };
        ThemeService.ThemeChanged += OnTheme;
        Loaded += (_, _) =>
        {
            Unhook();
            _window = Window.GetWindow(this);
            if (_window is not null) _window.StateChanged += OnWindowState;
            SystemParameters.StaticPropertyChanged += OnSystemSetting;
            OnTheme();
        };
        Unloaded += (_, _) => { Rest(); _resizeDelay.Stop(); FollowLoad(false); Unhook(); };
        DataContextChanged += (_, _) => { FollowLoad(false); OnTheme(); };
        IsVisibleChanged += (_, _) => OnTheme();   // ventana oculta en la bandeja → animación detenida
    }

    private void Next()
    {
        if (!_moving || _timer.IsEnabled) return;
        _timer.Interval = TimeSpan.FromMilliseconds(Math.Clamp(_period - (Environment.TickCount64 - _frameAt), 10, _period));
        _timer.Start();
    }

    private void Rest() { _moving = false; _timer.Stop(); }

    private string Deco => ThemeService.CurrentTheme.Decoration;

    private void Unhook()
    {
        SystemParameters.StaticPropertyChanged -= OnSystemSetting;
        if (_window is not null) _window.StateChanged -= OnWindowState;
        _window = null;
    }

    private void OnSystemSetting(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.ClientAreaAnimation)) OnTheme();
    }

    // Minimizada no se anima: el temporizador se detiene y se reanuda al volver.
    private void OnWindowState(object? sender, EventArgs e) => OnTheme();

    private void OnTheme()
    {
        if (Deco != _sceneKey)
        {
            _sceneKey = Deco;
            _scene = SceneCatalog.Create(_sceneKey);
            _still = null; _t = SceneStart; _resizeDelay.Stop();
        }
        bool animated = _scene is not null || MovesBackdrop(Deco);
        bool slow = _scene is not null && RenderCapability.Tier >> 16 == 0;   // sin aceleración de video
        _period = slow ? 100 : Deco is "eq" ? 90 : 50;
        bool seen = IsLoaded && IsVisible && _window?.WindowState != WindowState.Minimized;
        if (animated && seen && CanAnimate)
        {
            if (!_moving) _clock.Restart();
            _moving = true;
            Next();
        }
        else Rest();
        // también con las animaciones apagadas: el cuadro queda quieto, pero los números son los de la PC
        FollowLoad(seen && _scene is ILoadScene);
        InvalidateVisual();
    }

    // ---------- Uso de la PC en las escenas ----------
    private const double LoadSeconds = 0.7;   // constante del suavizado: en unos 2 s llega al valor real
    private LiveMonitorViewModel? _live;      // no es null mientras se está suscripto
    private SceneLoad _load = SceneLoad.Empty, _target = SceneLoad.Empty;

    /// <summary>Se suscribe al monitor solo mientras hay una escena que lo usa y está a la vista.</summary>
    private void FollowLoad(bool follow)
    {
        if (follow == (_live is not null)) return;
        if (!follow)
        {
            _live!.Sampled -= OnSample;
            _live.Unsubscribe(this);
            _live = null;
            return;
        }
        if ((DataContext as MainViewModel)?.LiveMonitor is not { } live) return;
        _live = live;
        live.Sampled += OnSample;
        // lo último que se vio, para no esperar a la primera lectura
        if (live.Cpu.Count > 0)
            _target = Load(live.Cpu.CurrentValue, live.Ram.CurrentValue, live.HasGpu ? live.Gpu.CurrentValue : null,
                AppSettings.MonDiskActivity ? live.Disk.CurrentValue : null,
                live.CpuTempValue > 0 ? live.CpuTempValue : null, live.GpuTempValue > 0 ? live.GpuTempValue : null);
        _load = _target;
        live.Subscribe(this, LiveNeed.Background);
    }

    private static Specs.Core.AppSettings AppSettings => Specs.Core.AppSettings.Current;

    private void OnSample(LiveSample s)
    {
        _target = Load(s.CpuPercent, s.RamPercent, s.GpuPercent, AppSettings.MonDiskActivity ? s.DiskPercent : null, s.CpuTempC, s.GpuTempC);
        if (_moving) return;
        _load = _target;   // sin animación no hay quien lo acerque de a poco
        InvalidateVisual();
    }

    private static SceneLoad Load(double cpu, double? ram, double? gpu, double? disk, double? cpuTemp, double? gpuTemp)
    {
        static double Part(double percent) => Math.Clamp(percent / 100, 0, 1);
        static double? Maybe(double? percent) => percent is { } p ? Part(p) : null;
        double use = Part(cpu);
        // 40 a 90 °C; sin sensor, el uso
        double temp = cpuTemp is { } deg ? Math.Clamp((deg - 40) / 50, 0, 1) : use;
        return new SceneLoad(use, temp, ram > 0 ? Maybe(ram) : null, Maybe(gpu), Maybe(disk), cpuTemp, gpuTemp);
    }

    /// <summary>Acerca la carga que se muestra al valor real de a poco, sin saltos.</summary>
    private void SmoothLoad(double dt)
    {
        double k = 1 - Math.Exp(-dt / LoadSeconds);
        double Near(double from, double to) => from + (to - from) * k;
        double? Maybe(double? from, double? to) => to is { } b ? Near(from ?? b, b) : null;
        _load = new SceneLoad(Near(_load.Cpu, _target.Cpu), Near(_load.Temp, _target.Temp),
            Maybe(_load.Ram, _target.Ram), Maybe(_load.Gpu, _target.Gpu), Maybe(_load.Disk, _target.Disk),
            _target.CpuTempC, _target.GpuTempC);
    }

    private void Step()
    {
        int n = Math.Max(24, (int)(ActualWidth / 26));
        if (_bars.Length != n) { _bars = new double[n]; _targets = new double[n]; }
        _phase += 0.12;
        for (int i = 0; i < n; i++)
        {
            if (_rnd.NextDouble() < 0.18)
                _targets[i] = 0.15 + 0.85 * Math.Pow(_rnd.NextDouble(), 1.6) * (0.6 + 0.4 * Math.Sin(i * 0.35 + _phase));
            _bars[i] += (_targets[i] - _bars[i]) * 0.35;
        }
    }

    private static Color Res(string key, Color fallback)
        => Application.Current?.TryFindResource(key) is SolidColorBrush b ? b.Color : fallback;

    private static SolidColorBrush A(Color c, byte alpha) { var b = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B)); b.Freeze(); return b; }

    private bool _renderErrorLogged;

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 10 || h < 10 || double.IsNaN(w) || double.IsNaN(h)) return;
        try { RenderBackdrop(dc, w, h); }
        catch (Exception ex)
        {
            if (!_renderErrorLogged) { _renderErrorLogged = true; Specs.Core.Log.Warn($"SkinBackdrop: {ex.Message}"); }
        }
    }

    private void RenderBackdrop(DrawingContext dc, double w, double h)
    {
        var accent = Res("AccentBrush", Colors.DodgerBlue);
        var c2 = Res("Chart2Brush", Colors.Cyan);
        var c4 = Res("Chart4Brush", Colors.HotPink);

        if (_scene is not null) { DrawScene(dc, w, h); return; }

        switch (Deco)
        {
            case "eq": DrawEq(dc, w, h, accent, c2, c4); break;
            case "eqled": DrawLed(dc, w, h); break;
            case "w98": DrawPolys(dc, w, h); break;
            case "image": DrawImage(dc, w, h); break;
            case "xp" or "aerowater" or "aeronature" or "aeroaurora": _aero.Draw(dc, Deco, w, h); break;
            case var d when NeonDeepScenes.Handles(d): _deep.Draw(dc, d, w, h); break;
            case "pixel": DrawPixel(dc, w, h, accent, c2); break;
            case "pixel16": DrawBlack16(dc, w, h); break;
            case "fami": DrawFami(dc, w, h); break;
            case "nes": DrawNes(dc, w, h); break;
            case "ps1": DrawPs1(dc, w, h); break;
            case "citypop" or "tokyonight" or "pixelcity": DrawCityCached(dc, w, h); break;
            case "scan": DrawScan(dc, w, h, accent); break;
            case "rgb": DrawRgb(dc, w, h); break;
            case "sunset": DrawSunset(dc, w, h, c2); break;
        }
    }

    // ---------- Escenas animadas (ISkinScene) ----------
    private const double SceneStart = 4;
    private readonly System.Diagnostics.Stopwatch _clock = new();
    private readonly Lienzo _lienzo = new();
    private readonly DispatcherTimer _resizeDelay = new() { Interval = TimeSpan.FromMilliseconds(150) };
    private ISkinScene? _scene;
    private string _sceneKey = "";
    private System.Windows.Media.Imaging.BitmapSource? _still;
    private (double W, double H, double Dpi) _built, _wanted;
    private bool _rebuild;
    private double _t = SceneStart;

    private void DrawScene(DrawingContext dc, double w, double h)
    {
        var now = (w, h, VisualTreeHelper.GetDpi(this).DpiScaleX);
        if (_still is null || _rebuild) BuildStill(now);
        else if (now != _built && now != _wanted)
        {
            // mientras se redimensiona se muestra la capa anterior estirada
            _wanted = now;
            _resizeDelay.Stop(); _resizeDelay.Start();
        }
        var (bw, bh, dpi) = _built;
        bool stale = now != _built;
        dc.DrawImage(_still, stale ? new Rect(0, 0, w, h) : new Rect(0, 0, _still!.PixelWidth / dpi, _still.PixelHeight / dpi));
        if (stale) dc.PushTransform(new ScaleTransform(w / bw, h / bh));
        _lienzo.Dpi = dpi;
        (_scene as ILoadScene)?.SetLoad(_load);
        using (_lienzo.Begin(dc)) _scene!.Draw(_lienzo, bw, bh, _t);
        if (stale) dc.Pop();
    }

    private void BuildStill((double W, double H, double Dpi) size)
    {
        var (w, h, dpi) = size;
        _scene!.Resize(w, h);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        using (_lienzo.Begin(dc))
            _scene.Still(_lienzo, w, h);
        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(
            (int)Math.Ceiling(w * dpi), (int)Math.Ceiling(h * dpi), 96 * dpi, 96 * dpi, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        _still = rtb;
        _built = _wanted = size;
        _rebuild = false;
        _resizeDelay.Stop();
    }

    // ---------- DJ Neón ----------
    private void DrawEq(DrawingContext dc, double w, double h, Color accent, Color c2, Color c4)
    {
        if (_bars.Length == 0) Step();
        int n = _bars.Length;
        double bw = w / n;
        var grad = new LinearGradientBrush(Color.FromArgb(70, c4.R, c4.G, c4.B), Color.FromArgb(10, c2.R, c2.G, c2.B), 90);
        grad.Freeze();
        for (int i = 0; i < n; i++)
        {
            double bh = _bars[i] * h * 0.42;
            // barra segmentada tipo ecualizador
            for (double y = h - 4; y > h - bh; y -= 9)
                dc.DrawRectangle(grad, null, new Rect(i * bw + 1, y - 6, Math.Max(1, bw - 2), 6));
        }
        // onda de sonido
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            double mid = h * 0.34;
            ctx.BeginFigure(new Point(0, mid), false, false);
            for (double x = 0; x <= w; x += 6)
            {
                double env = Math.Sin(x / w * Math.PI);
                double y = mid + Math.Sin(x * 0.045 + _phase * 2) * 22 * env + Math.Sin(x * 0.11 - _phase * 3) * 9 * env;
                ctx.LineTo(new Point(x, y), true, true);
            }
        }
        geo.Freeze();
        dc.DrawGeometry(null, new Pen(A(c2, 60), 2), geo);
        // destellos
        var rnd = new Random(3);
        for (int i = 0; i < 40; i++)
        {
            double x = rnd.NextDouble() * w, y = rnd.NextDouble() * h * 0.7;
            double tw = 0.5 + 0.5 * Math.Sin(_phase * 1.5 + i);
            dc.DrawEllipse(A(accent, (byte)(40 + 90 * tw)), null, new Point(x, y), 1.4, 1.4);
        }
    }

    // ---------- DJ Neón Negro: vúmetro de barras LED ----------
    private double[] _led = Array.Empty<double>(), _ledTarget = Array.Empty<double>(), _peak = Array.Empty<double>();
    private int[] _peakHold = Array.Empty<int>();
    private const double LedSeg = 7, LedGap = 3;
    private static readonly Color LedGreen = Color.FromRgb(0x2B, 0xFF, 0x5A), LedYellow = Color.FromRgb(0xFF, 0xE1, 0x1A), LedRed = Color.FromRgb(0xFF, 0x2B, 0x2B);
    private Brush? _litG, _litY, _litR, _dimG, _dimY, _dimR;
    private (double colW, double bottom) _ledKey;

    private void StepLed()
    {
        int n = Math.Clamp((int)(ActualWidth / 22), 16, 120);
        if (_led.Length != n)
        {
            _led = new double[n]; _ledTarget = new double[n]; _peak = new double[n]; _peakHold = new int[n];
        }
        _phase += 0.09;
        bool kick = _rnd.NextDouble() < 0.12;   // «golpe de bombo»: levanta las frecuencias graves
        for (int i = 0; i < n; i++)
        {
            double band = i / (double)(n - 1);
            if (_rnd.NextDouble() < 0.25)
                _ledTarget[i] = Math.Clamp((0.2 + 0.75 * _rnd.NextDouble()) * (1 - 0.45 * band) + 0.12 * Math.Sin(_phase * 2 + i * 0.5), 0.04, 1);
            if (kick && band < 0.35) _ledTarget[i] = Math.Min(1, _ledTarget[i] + 0.4);
            double d = _ledTarget[i] - _led[i];
            _led[i] += d > 0 ? d * 0.6 : d * 0.16;   // sube rápido, baja lento (como un vúmetro)
            if (_led[i] >= _peak[i]) { _peak[i] = _led[i]; _peakHold[i] = 12; }
            else if (_peakHold[i] > 0) _peakHold[i]--;
            else _peak[i] = Math.Max(_led[i], _peak[i] - 0.025);
        }
    }

    /// <summary>Pincel en mosaico: un LED por celda (columna × segmento), alineado con la base del vúmetro.</summary>
    private static Brush LedTile(Color c, byte alpha, double colW, double bottom)
    {
        double gapX = Math.Max(2, colW * 0.18);
        var led = new GeometryDrawing(new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B)), null,
            new RectangleGeometry(new Rect(gapX / 2, LedGap, Math.Max(1, colW - gapX), LedSeg), 1.2, 1.2));
        var tile = new DrawingGroup();
        tile.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, colW, LedSeg + LedGap))));
        tile.Children.Add(led);
        var b = new DrawingBrush(tile)
        {
            TileMode = TileMode.Tile, Stretch = Stretch.Fill,
            Viewbox = new Rect(0, 0, colW, LedSeg + LedGap), ViewboxUnits = BrushMappingMode.Absolute,
            Viewport = new Rect(0, bottom, colW, LedSeg + LedGap), ViewportUnits = BrushMappingMode.Absolute,
        };
        b.Freeze();
        return b;
    }

    private void DrawLed(DrawingContext dc, double w, double h)
    {
        if (_led.Length == 0) StepLed();
        int n = _led.Length;
        double colW = w / n, pitch = LedSeg + LedGap, bottom = h - 6;
        int segs = (int)(h * 0.55 / pitch);
        if (segs < 4 || colW < 4) return;
        if (_litG is null || _ledKey != (colW, bottom))
        {
            _ledKey = (colW, bottom);
            _litG = LedTile(LedGreen, 215, colW, bottom); _litY = LedTile(LedYellow, 215, colW, bottom); _litR = LedTile(LedRed, 225, colW, bottom);
            _dimG = LedTile(LedGreen, 26, colW, bottom); _dimY = LedTile(LedYellow, 26, colW, bottom); _dimR = LedTile(LedRed, 30, colW, bottom);
        }
        int gEnd = (int)Math.Round(segs * 0.55), yEnd = (int)Math.Round(segs * 0.8);
        // LEDs apagados (se ven tenues, como en un equipo de audio)
        dc.DrawRectangle(_dimG, null, new Rect(0, bottom - gEnd * pitch, w, gEnd * pitch));
        dc.DrawRectangle(_dimY, null, new Rect(0, bottom - yEnd * pitch, w, (yEnd - gEnd) * pitch));
        dc.DrawRectangle(_dimR, null, new Rect(0, bottom - segs * pitch, w, (segs - yEnd) * pitch));
        for (int i = 0; i < n; i++)
        {
            double x = i * colW;
            int lit = Math.Clamp((int)Math.Round(_led[i] * segs), 0, segs);
            int g = Math.Min(lit, gEnd);
            if (g > 0) dc.DrawRectangle(_litG, null, new Rect(x, bottom - g * pitch, colW, g * pitch));
            if (lit > gEnd) { int top = Math.Min(lit, yEnd); dc.DrawRectangle(_litY, null, new Rect(x, bottom - top * pitch, colW, (top - gEnd) * pitch)); }
            if (lit > yEnd) dc.DrawRectangle(_litR, null, new Rect(x, bottom - lit * pitch, colW, (lit - yEnd) * pitch));
            // LED de pico que queda un instante arriba y cae despacio
            int p = Math.Clamp((int)Math.Round(_peak[i] * segs), 0, segs);
            if (p > lit && p > 0)
            {
                var pb = p > yEnd ? _litR : p > gEnd ? _litY : _litG;
                dc.DrawRectangle(pb, null, new Rect(x, bottom - p * pitch, colW, pitch));
            }
        }
        // línea de osciloscopio tenue arriba
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            double mid = h * 0.22;
            ctx.BeginFigure(new Point(0, mid), false, false);
            for (double x = 0; x <= w; x += 6)
            {
                double env = Math.Sin(x / w * Math.PI);
                double y = mid + Math.Sin(x * 0.05 + _phase * 2.2) * 16 * env + Math.Sin(x * 0.13 - _phase * 3.1) * 6 * env;
                ctx.LineTo(new Point(x, y), true, true);
            }
        }
        geo.Freeze();
        dc.DrawGeometry(null, new Pen(A(LedGreen, 55), 1.5), geo);
    }

    // ---------- Escritorio clásico 98: protector de pantalla de polígonos ----------
    private sealed class Poly
    {
        public readonly Point[] P = new Point[4];
        public readonly Vector[] V = new Vector[4];
        public readonly Queue<Point[]> Trail = new();
        public double Hue;
    }
    private Poly[]? _polys;

    private void StepPolys()
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 20 || h < 20) return;
        if (_polys is null)
        {
            _polys = new Poly[2];
            for (int k = 0; k < 2; k++)
            {
                var p = new Poly { Hue = k * 0.5 };
                for (int i = 0; i < 4; i++)
                {
                    p.P[i] = new Point(_rnd.NextDouble() * w, _rnd.NextDouble() * h);
                    p.V[i] = new Vector((_rnd.NextDouble() < 0.5 ? -1 : 1) * (2.5 + _rnd.NextDouble() * 4), (_rnd.NextDouble() < 0.5 ? -1 : 1) * (2.5 + _rnd.NextDouble() * 4));
                }
                _polys[k] = p;
            }
        }
        foreach (var p in _polys)
        {
            for (int i = 0; i < 4; i++)
            {
                var pt = p.P[i] + p.V[i];
                if (pt.X < 0 || pt.X > w) { p.V[i].X = -p.V[i].X; pt.X = Math.Clamp(pt.X, 0, w); }
                if (pt.Y < 0 || pt.Y > h) { p.V[i].Y = -p.V[i].Y; pt.Y = Math.Clamp(pt.Y, 0, h); }
                p.P[i] = pt;
            }
            p.Trail.Enqueue((Point[])p.P.Clone());
            while (p.Trail.Count > 9) p.Trail.Dequeue();
            p.Hue = (p.Hue + 0.003) % 1;
        }
    }

    private static Color Hsv(double hue, double s, double v)
    {
        double h6 = hue * 6, f = h6 - Math.Floor(h6);
        double p = v * (1 - s), q = v * (1 - s * f), t = v * (1 - s * (1 - f));
        var (r, g, b) = ((int)Math.Floor(h6) % 6) switch { 0 => (v, t, p), 1 => (q, v, p), 2 => (p, v, t), 3 => (p, q, v), 4 => (t, p, v), _ => (v, p, q) };
        return Color.FromRgb((byte)(r * 255), (byte)(g * 255), (byte)(b * 255));
    }

    private void DrawPolys(DrawingContext dc, double w, double h)
    {
        if (_polys is null) StepPolys();
        if (_polys is null) return;
        foreach (var p in _polys)
        {
            var col = Hsv(p.Hue, 0.85, 1);
            int count = p.Trail.Count, j = 0;
            foreach (var pts in p.Trail)
            {
                j++;
                byte alpha = (byte)(35 + 190 * j / Math.Max(1, count));
                var geo = new StreamGeometry();
                using (var ctx = geo.Open())
                {
                    ctx.BeginFigure(pts[0], false, true);
                    ctx.PolyLineTo(new[] { pts[1], pts[2], pts[3] }, true, false);
                }
                geo.Freeze();
                dc.DrawGeometry(null, new Pen(A(col, alpha), j == count ? 2 : 1.4), geo);
            }
        }
    }

    // ---------- Tema personalizado: imagen de fondo ----------
    private System.Windows.Media.Imaging.BitmapImage? _img;
    private string _imgPath = "";

    private void DrawImage(DrawingContext dc, double w, double h)
    {
        var path = Specs.Core.AppSettings.Current.CustomImage;
        if (path != _imgPath)
        {
            _imgPath = path; _img = null;
            try
            {
                if (System.IO.File.Exists(path))
                {
                    var b = new System.Windows.Media.Imaging.BitmapImage();
                    b.BeginInit();
                    b.UriSource = new Uri(path);
                    b.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    b.CreateOptions = System.Windows.Media.Imaging.BitmapCreateOptions.IgnoreImageCache;
                    b.DecodePixelWidth = 2560;
                    b.EndInit();
                    b.Freeze();
                    _img = b;
                }
            }
            catch (Exception ex) { Specs.Core.Log.Warn($"Background image: {ex.Message}"); }
        }
        if (_img is null || _img.PixelWidth == 0) return;
        double scale = Math.Max(w / _img.Width, h / _img.Height);   // llenar recortando (como «Rellenar» en Windows)
        double iw = _img.Width * scale, ih = _img.Height * scale;
        dc.PushOpacity(Math.Clamp(Specs.Core.AppSettings.Current.CustomImageOpacity, 0.05, 1));
        dc.DrawImage(_img, new Rect((w - iw) / 2, (h - ih) / 2, iw, ih));
        dc.Pop();
    }

    // ---------- Arcade 16 bits ----------
    private static void DrawPixel(DrawingContext dc, double w, double h, Color accent, Color c2)
    {
        var grid = new Pen(A(Color.FromRgb(90, 110, 255), 26), 1);
        for (double x = 0; x < w; x += 24) dc.DrawLine(grid, new Point(x, 0), new Point(x, h));
        for (double y = 0; y < h; y += 24) dc.DrawLine(grid, new Point(0, y), new Point(w, y));
        // horizonte en perspectiva
        double hz = h * 0.72;
        var floor = new Pen(A(accent, 55), 2);
        for (int i = -20; i <= 20; i++) dc.DrawLine(floor, new Point(w / 2 + i * 18, hz), new Point(w / 2 + i * 160, h));
        for (int k = 0; k < 8; k++) { double y = hz + Math.Pow(k / 8.0, 2) * (h - hz); dc.DrawLine(floor, new Point(0, y), new Point(w, y)); }
        // estrellas pixeladas
        var rnd = new Random(11);
        for (int i = 0; i < 60; i++)
        {
            double x = Math.Round(rnd.NextDouble() * w / 4) * 4, y = Math.Round(rnd.NextDouble() * hz / 4) * 4;
            dc.DrawRectangle(A(i % 3 == 0 ? c2 : Colors.White, 110), null, new Rect(x, y, 4, 4));
        }
    }

    // ---------- Negro 16-BIT ----------
    private static readonly FontFamily PixelFont = new(new Uri("pack://application:,,,/"), "./Assets/Fonts/#Press Start 2P");

    private void DrawBlack16(DrawingContext dc, double w, double h)
    {
        var red = Color.FromRgb(0xE6, 0x00, 0x12);
        var blue = Color.FromRgb(0x1F, 0x6F, 0xE5);

        // surcos horizontales de la carcasa
        var groove = new Pen(A(Colors.White, 10), 1);
        for (double y = 0; y < h; y += 5) dc.DrawLine(groove, new Point(0, y), new Point(w, y));

        // grilla de cuadros negros como en las cajas de los juegos
        var box = new Pen(A(Colors.White, 14), 1);
        for (double x = 0; x < w; x += 64) dc.DrawLine(box, new Point(x, 0), new Point(x, h));
        for (double y = 0; y < h; y += 64) dc.DrawLine(box, new Point(0, y), new Point(w, y));

        // anillos concéntricos (zona del cartucho)
        var ring = new Pen(A(Colors.White, 16), 2);
        var c = new Point(w * 0.84, h * 0.30);
        for (int i = 1; i <= 7; i++) dc.DrawEllipse(null, ring, c, 22 * i, 22 * i);
        dc.DrawEllipse(A(red, 60), null, c, 18, 18);

        // franja roja con la leyenda 16-BIT y filete azul
        double bandY = h * 0.80, bandH = Math.Max(34, h * 0.07);
        dc.DrawRectangle(A(red, 150), null, new Rect(0, bandY, w, bandH));
        dc.DrawRectangle(A(blue, 170), null, new Rect(0, bandY + bandH, w, 4));
        dc.DrawRectangle(A(Colors.White, 40), null, new Rect(0, bandY - 3, w, 1));
        var ft = Text16("16-BIT", bandH * 0.62, A(Colors.White, 210));
        for (double x = w - ft.Width - 40; x > -ft.Width; x -= ft.Width + 90)
            dc.DrawText(ft, new Point(x, bandY + (bandH - ft.Height) / 2));

        // pequeños píxeles rojos/azules arriba a la izquierda
        for (int y = 0; y < 6; y++)
            for (int x = 0; x < 12 - y * 2; x++)
                if ((x + y) % 2 == 0) dc.DrawRectangle(A(x % 4 == 0 ? blue : red, 70), null, new Rect(10 + x * 12, 10 + y * 12, 6, 6));
    }

    private FormattedText Text16(string s, double size, Brush b)
        => new(s, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
               new Typeface(PixelFont, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, b,
               VisualTreeHelper.GetDpi(this).PixelsPerDip);

    // ---------- 8-Bit Rojo y Crema ----------
    private void DrawFami(DrawingContext dc, double w, double h)
    {
        var maroon = Color.FromRgb(0x8E, 0x1B, 0x22);
        var gold = Color.FromRgb(0xC9, 0x9A, 0x3B);
        // franjas bordó arriba y abajo con filete dorado (como la carcasa)
        dc.DrawRectangle(A(maroon, 200), null, new Rect(0, 0, w, 10));
        dc.DrawRectangle(A(gold, 200), null, new Rect(0, 10, w, 2));
        double bandH = Math.Max(40, h * 0.09), y = h - bandH;
        dc.DrawRectangle(A(maroon, 215), null, new Rect(0, y, w, bandH));
        dc.DrawRectangle(A(gold, 220), null, new Rect(0, y - 3, w, 3));
        var ft = Text16("8-BIT", bandH * 0.55, A(Color.FromRgb(0xF3, 0xEA, 0xD7), 235));
        dc.DrawText(ft, new Point(w - ft.Width - 30, y + (bandH - ft.Height) / 2));
        // cruceta y botones pixelados (control genérico)
        double px = 6, ox = 30, oy = y + (bandH - 3 * px) / 2;
        var cream = A(Color.FromRgb(0xF3, 0xEA, 0xD7), 220);
        foreach (var (cx, cy) in new[] { (1, 0), (0, 1), (1, 1), (2, 1), (1, 2) })
            dc.DrawRectangle(cream, null, new Rect(ox + cx * px, oy + cy * px, px, px));
        dc.DrawEllipse(A(gold, 230), null, new Point(ox + 60, oy + px * 1.5), px * 1.1, px * 1.1);
        dc.DrawEllipse(A(gold, 230), null, new Point(ox + 80, oy + px * 1.5), px * 1.1, px * 1.1);
        // patrón de píxeles suave
        for (int yy = 0; yy < h - bandH - 20; yy += 32)
            for (int xx = (yy / 32 % 2) * 16; xx < w; xx += 32)
                dc.DrawRectangle(A(maroon, 14), null, new Rect(xx, 20 + yy, 4, 4));
    }

    // ---------- 8-Bit Gris ----------
    private void DrawNes(DrawingContext dc, double w, double h)
    {
        var dark = Color.FromRgb(0x3A, 0x3A, 0x3A);
        var red = Color.FromRgb(0xD3, 0x12, 0x1D);
        // mitad inferior gris oscuro con nervaduras negras
        double split = h * 0.72;
        dc.DrawRectangle(A(dark, 120), null, new Rect(0, split, w, h - split));
        for (double y = split + 10; y < h; y += 8) dc.DrawRectangle(A(Colors.Black, 70), null, new Rect(0, y, w, 3));
        // franja negra separadora y leyenda roja
        dc.DrawRectangle(A(Colors.Black, 170), null, new Rect(0, split - 22, w, 22));
        var ft = Text16("8-BIT SYSTEM", 11, A(red, 240));
        dc.DrawText(ft, new Point(w - ft.Width - 24, split - 22 + (22 - ft.Height) / 2));
        // ranuras de ventilación arriba a la derecha
        for (int i = 0; i < 10; i++) dc.DrawRectangle(A(Colors.Black, 45), null, new Rect(w - 200 + i * 16, 20, 8, 46));
        // grilla de píxeles
        var g = new Pen(A(Colors.Black, 10), 1);
        for (double x = 0; x < w; x += 16) dc.DrawLine(g, new Point(x, 0), new Point(x, split - 22));
    }

    // ---------- 32-Bit Gris ----------
    private static void DrawPs1(DrawingContext dc, double w, double h)
    {
        // polígonos en baja resolución (malla 3D)
        var rnd = new Random(32);
        var mesh = new Pen(A(Color.FromRgb(0x2A, 0x5D, 0xB0), 26), 1);
        int cols = 14, rows = 8;
        var pts = new Point[cols + 1, rows + 1];
        for (int i = 0; i <= cols; i++)
            for (int j = 0; j <= rows; j++)
                pts[i, j] = new Point(w * i / cols + rnd.Next(-14, 14), h * 0.15 + h * 0.5 * j / rows + rnd.Next(-10, 10));
        for (int i = 0; i < cols; i++)
            for (int j = 0; j < rows; j++)
            {
                dc.DrawLine(mesh, pts[i, j], pts[i + 1, j]);
                dc.DrawLine(mesh, pts[i, j], pts[i, j + 1]);
                dc.DrawLine(mesh, pts[i, j], pts[i + 1, j + 1]);
            }
        // disco compacto con reflejo de arco iris
        var c = new Point(w * 0.86, h * 0.80);
        double r = Math.Min(w, h) * 0.24;
        var sheen = new LinearGradientBrush(new GradientStopCollection
        {
            new(Color.FromArgb(90, 255, 120, 160), 0), new(Color.FromArgb(90, 255, 230, 120), 0.25),
            new(Color.FromArgb(90, 120, 255, 170), 0.5), new(Color.FromArgb(90, 120, 170, 255), 0.75),
            new(Color.FromArgb(90, 210, 130, 255), 1),
        }, 35);
        sheen.Freeze();
        dc.DrawEllipse(A(Color.FromRgb(0xE8, 0xE9, 0xEB), 160), new Pen(A(Colors.Black, 40), 1), c, r, r);
        dc.DrawEllipse(sheen, null, c, r * 0.97, r * 0.97);
        for (int i = 1; i < 6; i++) dc.DrawEllipse(null, new Pen(A(Colors.White, 40), 1), c, r * (0.35 + i * 0.12), r * (0.35 + i * 0.12));
        dc.DrawEllipse(A(Color.FromRgb(0xBF, 0xC1, 0xC4), 255), new Pen(A(Colors.Black, 50), 1), c, r * 0.18, r * 0.18);
        // cuatro puntos de color (verde, rojo, azul, rosa)
        Color[] dots = { Color.FromRgb(0x2E, 0xB8, 0x8A), Color.FromRgb(0xE0, 0x4E, 0x5B), Color.FromRgb(0x5A, 0x8C, 0xE0), Color.FromRgb(0xE0, 0x8A, 0xC8) };
        for (int i = 0; i < 4; i++) dc.DrawEllipse(A(dots[i], 200), null, new Point(30 + i * 22, h - 28), 6, 6);
        // línea de "lomo" gris oscura
        dc.DrawRectangle(A(Color.FromRgb(0x6B, 0x6E, 0x73), 90), null, new Rect(0, h * 0.68, w, 2));
    }

    // ================= Escenas de ciudad (se dibujan una vez por tamaño y se guardan) =================
    private ImageSource? _cityCache;
    private string _cityKey = "";

    private void DrawCityCached(DrawingContext dc, double w, double h)
    {
        string deco = Deco;
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        string key = $"{deco}|{(int)w}|{(int)h}|{dpi:0.00}";
        if (_cityCache is null || _cityKey != key)
        {
            if (deco == "pixelcity")
            {
                _cityCache = PixelCityScene.Build(w, h, dpi);   // pixel art nítido, ampliado con factor entero
            }
            else
            {
                var dv = new DrawingVisual();
                using (var c = dv.RenderOpen())
                {
                    if (deco == "citypop") SceneCityPop(c, w, h);
                    else SceneTokyoNight(c, w, h, false);
                }
                int pw = Math.Max(1, (int)Math.Ceiling(w * dpi)), ph = Math.Max(1, (int)Math.Ceiling(h * dpi));
                var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(pw, ph, 96 * dpi, 96 * dpi, PixelFormats.Pbgra32);
                rtb.Render(dv);
                rtb.Freeze();
                _cityCache = rtb;
            }
            _cityKey = key;
        }
        // El mapa de bits ya está a la resolución real de la pantalla: se dibuja 1:1, sin reescalar.
        var src = (System.Windows.Media.Imaging.BitmapSource)_cityCache;
        dc.DrawImage(src, new Rect(0, 0, src.PixelWidth / dpi, src.PixelHeight / dpi));
    }

    private static Brush V(double y0, double y1, params (double off, string hex)[] stops)
    {
        var g = new LinearGradientBrush { StartPoint = new Point(0, y0), EndPoint = new Point(0, y1) };
        foreach (var (o, hx) in stops) g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(hx), o));
        g.Freeze();
        return g;
    }

    private static SolidColorBrush S(string hex, byte alpha = 255)
    {
        var c = (Color)ColorConverter.ConvertFromString(hex);
        var b = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
        b.Freeze();
        return b;
    }

    /// <summary>Torre reticulada roja y blanca (silueta inspirada en la torre de Tokio).</summary>
    private static void TokyoTower(DrawingContext dc, double x, double baseY, double height, Brush body, Brush light)
    {
        double half = height * 0.22;
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(x - half, baseY), true, true);
            c.QuadraticBezierTo(new Point(x - half * 0.25, baseY - height * 0.45), new Point(x - 2, baseY - height), true, true);
            c.LineTo(new Point(x + 2, baseY - height), true, true);
            c.QuadraticBezierTo(new Point(x + half * 0.25, baseY - height * 0.45), new Point(x + half, baseY), true, true);
            c.LineTo(new Point(x + half * 0.55, baseY), true, true);
            c.QuadraticBezierTo(new Point(x, baseY - height * 0.18), new Point(x - half * 0.55, baseY), true, true);
        }
        g.Freeze();
        dc.DrawGeometry(body, null, g);
        // celosía
        var lattice = new Pen(light, Math.Max(0.6, height / 160));
        for (double t = 0.08; t < 0.95; t += 0.06)
        {
            double y = baseY - height * t;
            double ww = half * Math.Pow(1 - t, 1.6) + 2;
            dc.DrawLine(lattice, new Point(x - ww, y), new Point(x + ww, y));
        }
        // miradores
        dc.DrawRectangle(body, null, new Rect(x - half * 0.32, baseY - height * 0.40, half * 0.64, height * 0.035));
        dc.DrawRectangle(body, null, new Rect(x - half * 0.14, baseY - height * 0.66, half * 0.28, height * 0.025));
        dc.DrawRectangle(light, null, new Rect(x - half * 0.30, baseY - height * 0.392, half * 0.60, height * 0.008));
    }

    private static void Skyline(DrawingContext dc, double w, double baseY, double minH, double maxH, Brush body, int seed,
                                double minW, double maxW, Func<Random, Brush?>? window = null, double winSize = 3)
    {
        var r = new Random(seed);
        double x = -r.NextDouble() * 20;
        while (x < w)
        {
            double bw = minW + r.NextDouble() * (maxW - minW);
            double bh = minH + r.NextDouble() * (maxH - minH);
            dc.DrawRectangle(body, null, new Rect(x, baseY - bh, bw, bh));
            if (r.NextDouble() < 0.25) dc.DrawRectangle(body, null, new Rect(x + bw * 0.4, baseY - bh - bh * 0.08, Math.Max(1, bw * 0.08), bh * 0.08)); // antena
            if (window is not null)
                for (double wy = baseY - bh + winSize * 2; wy < baseY - winSize; wy += winSize * 2.2)
                    for (double wx = x + winSize; wx < x + bw - winSize; wx += winSize * 2)
                        if (window(r) is { } wb) dc.DrawRectangle(wb, null, new Rect(wx, wy, winSize, winSize * 1.2));
            x += bw + r.NextDouble() * 3;
        }
    }

    // ---------- City Pop Atardecer ----------
    private static void SceneCityPop(DrawingContext dc, double w, double h)
    {
        double hz = h * 0.70;
        dc.DrawRectangle(V(0, 1, (0, "#2B1E5C"), (0.35, "#7A3E8E"), (0.62, "#E0699A"), (0.82, "#FF9E7A"), (1, "#FFD38A")), null, new Rect(0, 0, w, hz));
        // nubes alargadas
        var cloud = S("#FFFFFF", 38);
        var rc = new Random(5);
        for (int i = 0; i < 9; i++)
        {
            double cy = h * (0.12 + rc.NextDouble() * 0.35), cx = rc.NextDouble() * w, cw = w * (0.12 + rc.NextDouble() * 0.2);
            dc.DrawRoundedRectangle(cloud, null, new Rect(cx, cy, cw, h * 0.012), 4, 4);
        }
        // sol con franjas
        var sunC = new Point(w * 0.5, hz - h * 0.03);
        double sr = h * 0.16;
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, hz)));
        dc.DrawEllipse(V(0, 1, (0, "#FFF3A8"), (0.6, "#FFB36B"), (1, "#FF6FA0")), null, sunC, sr, sr);
        for (int i = 0; i < 6; i++)
            dc.DrawRectangle(S("#E0699A", 210), null, new Rect(sunC.X - sr, sunC.Y - sr * 0.15 + i * sr * 0.13, sr * 2, 1.5 + i * 1.3));
        dc.Pop();
        // monte Fuji
        var fuji = new StreamGeometry();
        using (var c = fuji.Open())
        {
            c.BeginFigure(new Point(w * 0.02, hz), true, true);
            c.LineTo(new Point(w * 0.20, hz - h * 0.22), true, true);
            c.LineTo(new Point(w * 0.25, hz - h * 0.225), true, true);
            c.LineTo(new Point(w * 0.46, hz), true, true);
        }
        fuji.Freeze();
        dc.DrawGeometry(S("#8A62B5", 210), null, fuji);
        var snow = new StreamGeometry();
        using (var c = snow.Open())
        {
            c.BeginFigure(new Point(w * 0.165, hz - h * 0.18), true, true);
            c.LineTo(new Point(w * 0.20, hz - h * 0.22), true, true);
            c.LineTo(new Point(w * 0.25, hz - h * 0.225), true, true);
            c.LineTo(new Point(w * 0.29, hz - h * 0.18), true, true);
            c.LineTo(new Point(w * 0.26, hz - h * 0.19), true, true);
            c.LineTo(new Point(w * 0.235, hz - h * 0.175), true, true);
            c.LineTo(new Point(w * 0.21, hz - h * 0.19), true, true);
        }
        snow.Freeze();
        dc.DrawGeometry(S("#F6E9FF", 230), null, snow);
        // ciudad lejana y cercana
        Skyline(dc, w, hz, h * 0.04, h * 0.14, S("#9B6CB8", 200), 11, w * 0.02, w * 0.05);
        TokyoTower(dc, w * 0.73, hz, h * 0.36, S("#E8553A"), S("#FFE2C8", 200));
        Skyline(dc, w, hz, h * 0.06, h * 0.22, S("#4A2C6E", 235), 23, w * 0.025, w * 0.07,
                r => r.NextDouble() < 0.18 ? S(r.NextDouble() < 0.5 ? "#FFD27F" : "#FF9EC4", 220) : null, Math.Max(2, h * 0.006));
        // agua con reflejos
        dc.DrawRectangle(V(0, 1, (0, "#3A2260"), (1, "#1C1236")), null, new Rect(0, hz, w, h - hz));
        var refl = new Random(9);
        for (int i = 0; i < 26; i++)
        {
            double y = hz + 4 + i * (h - hz) / 26;
            double ww = sr * (1.6 - i * 0.04) * (0.6 + refl.NextDouble() * 0.5);
            dc.DrawRectangle(S(i % 3 == 0 ? "#FFB36B" : "#FF8FB8", (byte)Math.Max(30, 170 - i * 6)), null, new Rect(sunC.X - ww / 2, y, ww, 2));
        }
        // palmeras en primer plano (toque city pop)
        PalmSil(dc, w * 0.06, h, h * 0.42, 1);
        PalmSil(dc, w * 0.95, h, h * 0.36, -1);
    }

    private static void PalmSil(DrawingContext dc, double x, double baseY, double height, int lean)
    {
        var dark = S("#1A0F2E", 240);
        double tx = x + lean * height * 0.15, ty = baseY - height;
        var trunk = new StreamGeometry();
        using (var c = trunk.Open())
        {
            c.BeginFigure(new Point(x - 6, baseY), true, true);
            c.QuadraticBezierTo(new Point(x + lean * 4, baseY - height * 0.5), new Point(tx - 2, ty), true, true);
            c.LineTo(new Point(tx + 2, ty), true, true);
            c.QuadraticBezierTo(new Point(x + lean * 8 + 5, baseY - height * 0.5), new Point(x + 6, baseY), true, true);
        }
        trunk.Freeze();
        dc.DrawGeometry(dark, null, trunk);
        foreach (var a in new[] { -170.0, -140, -105, -70, -35, -8, 18 })
        {
            double rad = a * Math.PI / 180, len = height * 0.4;
            var end = new Point(tx + Math.Cos(rad) * len, ty + Math.Sin(rad) * len * 0.5 + len * 0.35);
            var leaf = new StreamGeometry();
            using (var c = leaf.Open())
            {
                c.BeginFigure(new Point(tx, ty), true, true);
                c.QuadraticBezierTo(new Point(tx + Math.Cos(rad) * len * 0.5, ty + Math.Sin(rad) * len * 0.6 - 12), end, true, true);
                c.QuadraticBezierTo(new Point(tx + Math.Cos(rad) * len * 0.5, ty + Math.Sin(rad) * len * 0.6 - 2), new Point(tx, ty), true, true);
            }
            leaf.Freeze();
            dc.DrawGeometry(dark, null, leaf);
        }
    }

    // ---------- Tokio Neón Nocturno / Ciudad Pixel Nocturna ----------
    private static void SceneTokyoNight(DrawingContext dc, double w, double h, bool pixel)
    {
        double street = h * 0.80;
        dc.DrawRectangle(V(0, 1, (0, "#04030D"), (0.55, "#180E3C"), (1, "#3A1A5E")), null, new Rect(0, 0, w, street));
        var rs = new Random(3);
        for (int i = 0; i < (pixel ? 40 : 90); i++)
        {
            double sz = pixel ? 1 : rs.NextDouble() * 1.4 + 0.4;
            dc.DrawRectangle(S("#FFFFFF", (byte)rs.Next(60, 200)), null, new Rect(rs.NextDouble() * w, rs.NextDouble() * street * 0.45, sz, sz));
        }
        // luna
        dc.DrawEllipse(S("#FFF6D6", 230), null, new Point(w * 0.82, h * 0.14), h * 0.05, h * 0.05);
        dc.DrawEllipse(S("#FFF6D6", 30), null, new Point(w * 0.82, h * 0.14), h * 0.09, h * 0.09);

        double unit = pixel ? 1.0 : Math.Max(2, h * 0.005);
        Brush? Win(Random r)
        {
            double p = r.NextDouble();
            if (p > 0.42) return null;
            return S(p < 0.25 ? "#FFD98A" : p < 0.33 ? "#8AF0FF" : p < 0.38 ? "#FFFFFF" : "#FF8AD8", (byte)r.Next(150, 240));
        }
        // capas de edificios
        Skyline(dc, w, street, h * 0.10, h * 0.30, S("#1A1238", 255), 31, w * 0.025, w * 0.06, Win, unit);
        if (!pixel) TokyoTower(dc, w * 0.30, street - h * 0.02, h * 0.42, S("#FF6A2A"), S("#FFD9A0", 220));
        else TokyoTower(dc, w * 0.30, street, h * 0.40, S("#FF6A2A"), S("#FFD9A0", 220));
        Skyline(dc, w, street, h * 0.18, h * 0.46, S("#0D0A22", 255), 47, w * 0.04, w * 0.09, Win, unit * 1.2);

        // carteles de neón verticales y horizontales
        var rn = new Random(77);
        string[] neon = { "#FF3CA8", "#3CD6FF", "#FFD23C", "#7CFF6B", "#B45CFF" };
        for (int i = 0; i < (int)(w / (pixel ? 30 : 110)); i++)
        {
            string col = neon[rn.Next(neon.Length)];
            double nx = rn.NextDouble() * w, ny = street - h * (0.15 + rn.NextDouble() * 0.25);
            bool vertical = rn.NextDouble() < 0.6;
            double nw = vertical ? Math.Max(3, h * 0.025) : Math.Max(8, h * 0.09), nh = vertical ? h * (0.10 + rn.NextDouble() * 0.1) : Math.Max(3, h * 0.03);
            if (!pixel) dc.DrawRoundedRectangle(S(col, 45), null, new Rect(nx - 6, ny - 6, nw + 12, nh + 12), 6, 6);   // brillo
            dc.DrawRectangle(S("#0A0614", 255), new Pen(S(col), pixel ? 1 : 2), new Rect(nx, ny, nw, nh));
            // trazos dentro del cartel (sugieren letras)
            int strokes = vertical ? (int)(nh / Math.Max(3, nw)) : (int)(nw / Math.Max(3, nh));
            for (int k = 0; k < strokes; k++)
            {
                var rr = vertical ? new Rect(nx + nw * 0.25, ny + 2 + k * nw, nw * 0.5, nw * 0.55) : new Rect(nx + 2 + k * nh, ny + nh * 0.25, nh * 0.55, nh * 0.5);
                if (rr.Bottom <= ny + nh && rr.Right <= nx + nw) dc.DrawRectangle(S(col, 230), null, rr);
            }
        }

        // calle
        dc.DrawRectangle(S(pixel ? "#2A2340" : "#120E22"), null, new Rect(0, street, w, h * 0.04));          // vereda
        dc.DrawRectangle(S("#08060F"), null, new Rect(0, street + h * 0.04, w, h - street));                    // asfalto
        if (pixel)
        {
            for (double x = 0; x < w; x += 8) dc.DrawRectangle(S("#3A3158"), null, new Rect(x, street, 1, h * 0.04)); // baldosas
            // faroles
            for (double x = w * 0.08; x < w; x += w * 0.22)
            {
                dc.DrawRectangle(S("#3B3550"), null, new Rect(x, street - h * 0.16, 1.5, h * 0.16));
                dc.DrawRectangle(S("#FFE9A8"), null, new Rect(x - 1.5, street - h * 0.17, 4.5, 2));
                dc.DrawRectangle(S("#FFE9A8", 40), null, new Rect(x - 6, street - h * 0.15, 13, h * 0.15));
            }
        }
        // líneas de carril
        for (double x = 0; x < w; x += pixel ? 16 : 70)
            dc.DrawRectangle(S("#FFFFFF", 90), null, new Rect(x, street + h * 0.11, pixel ? 6 : 34, pixel ? 1 : 3));
        // estelas de autos (rojas hacia un lado, blancas hacia el otro)
        var rcar = new Random(13);
        for (int i = 0; i < (pixel ? 6 : 14); i++)
        {
            bool tail = i % 2 == 0;
            double y = street + h * (tail ? 0.07 : 0.15) + rcar.NextDouble() * h * 0.03;
            double x = rcar.NextDouble() * w, len = w * (0.08 + rcar.NextDouble() * 0.18);
            var col = tail ? "#FF2E4D" : "#FFF2C4";
            if (!pixel) dc.DrawRectangle(S(col, 40), null, new Rect(x, y - 3, len, 7));
            dc.DrawRectangle(S(col, 220), null, new Rect(x, y, len, pixel ? 1 : 1.6));
        }
        // reflejos de neón en el piso mojado
        if (!pixel)
            for (int i = 0; i < 40; i++)
                dc.DrawRectangle(S(neon[rn.Next(neon.Length)], 35), null, new Rect(rn.NextDouble() * w, street + h * 0.05 + rn.NextDouble() * h * 0.14, w * 0.02, 2));
    }

    // ---------- Terminal hacker ----------
    private static void DrawScan(DrawingContext dc, double w, double h, Color accent)
    {
        var line = A(Colors.Black, 70);
        for (double y = 0; y < h; y += 3) dc.DrawRectangle(line, null, new Rect(0, y, w, 1));
        var glow = new RadialGradientBrush(Color.FromArgb(22, accent.R, accent.G, accent.B), Color.FromArgb(0, 0, 0, 0));
        glow.Freeze();
        dc.DrawRectangle(glow, null, new Rect(0, 0, w, h));
        var vign = new RadialGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(150, 0, 0, 0)) { GradientOrigin = new Point(0.5, 0.5) };
        vign.Freeze();
        dc.DrawRectangle(vign, null, new Rect(0, 0, w, h));
    }

    // ---------- Gamer RGB ----------
    private static void DrawRgb(DrawingContext dc, double w, double h)
    {
        void Glow(double cx, double cy, double r, Color c)
        {
            var b = new RadialGradientBrush(Color.FromArgb(55, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B));
            b.Freeze();
            dc.DrawEllipse(b, null, new Point(cx, cy), r, r);
        }
        Glow(w * 0.1, h * 0.1, h * 0.55, Color.FromRgb(255, 0, 140));
        Glow(w * 0.9, h * 0.3, h * 0.6, Color.FromRgb(0, 200, 255));
        Glow(w * 0.55, h * 1.0, h * 0.6, Color.FromRgb(120, 60, 255));
        var hex = new Pen(A(Colors.White, 10), 1);
        for (double y = 0; y < h; y += 34)
            for (double x = (y / 34 % 2) * 20; x < w; x += 40)
                dc.DrawEllipse(null, hex, new Point(x, y), 14, 14);
    }

    // ---------- Atardecer Miami ----------
    private static void DrawSunset(DrawingContext dc, double w, double h, Color teal)
    {
        var sky = new LinearGradientBrush(new GradientStopCollection
        {
            new(Color.FromArgb(0, 0, 0, 0), 0.0),
            new(Color.FromArgb(60, 255, 60, 150), 0.55),
            new(Color.FromArgb(95, 255, 140, 60), 1.0),
        }, 90);
        sky.Freeze();
        dc.DrawRectangle(sky, null, new Rect(0, 0, w, h));

        // sol con franjas
        double r = Math.Min(w, h) * 0.26, cx = w * 0.72, cy = h * 0.78;
        var sun = new LinearGradientBrush(Color.FromArgb(170, 255, 220, 90), Color.FromArgb(170, 255, 60, 140), 90);
        sun.Freeze();
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h * 0.82)));
        dc.DrawEllipse(sun, null, new Point(cx, cy), r, r);
        var gap = A(Color.FromRgb(40, 12, 50), 200);
        for (int i = 0; i < 7; i++)
        {
            double y = cy - r * 0.05 + i * (r * 0.12);
            dc.DrawRectangle(gap, null, new Rect(cx - r, y, 2 * r, 3 + i * 1.6));
        }
        dc.Pop();

        // mar / suelo con reflejos turquesa
        dc.DrawRectangle(A(Color.FromRgb(30, 8, 45), 170), null, new Rect(0, h * 0.82, w, h * 0.18));
        var refl = new Pen(A(teal, 80), 2);
        for (int i = 0; i < 6; i++) { double y = h * 0.84 + i * 9; dc.DrawLine(refl, new Point(cx - r + i * 18, y), new Point(cx + r - i * 18, y)); }

        Palm(dc, w * 0.08, h * 0.82, h * 0.42, -1);
        Palm(dc, w * 0.16, h * 0.82, h * 0.30, 1);
        Palm(dc, w * 0.95, h * 0.82, h * 0.36, -1);
    }

    private static void Palm(DrawingContext dc, double x, double baseY, double height, int lean)
    {
        var dark = A(Color.FromRgb(18, 4, 26), 235);
        var trunk = new StreamGeometry();
        double topX = x + lean * height * 0.18, topY = baseY - height;
        using (var ctx = trunk.Open())
        {
            ctx.BeginFigure(new Point(x - 7, baseY), true, true);
            ctx.QuadraticBezierTo(new Point(x + lean * height * 0.02, baseY - height * 0.5), new Point(topX - 3, topY), true, true);
            ctx.LineTo(new Point(topX + 3, topY), true, true);
            ctx.QuadraticBezierTo(new Point(x + lean * height * 0.06 + 6, baseY - height * 0.5), new Point(x + 7, baseY), true, true);
        }
        trunk.Freeze();
        dc.DrawGeometry(dark, null, trunk);
        double[] angles = { -165, -135, -100, -70, -35, -10, 20 };
        foreach (var a in angles)
        {
            double rad = a * Math.PI / 180, len = height * 0.42;
            var end = new Point(topX + Math.Cos(rad) * len, topY + Math.Sin(rad) * len * 0.55 + len * 0.35);
            var ctrl = new Point(topX + Math.Cos(rad) * len * 0.5, topY + Math.Sin(rad) * len * 0.6 - 10);
            var leaf = new StreamGeometry();
            using (var ctx = leaf.Open())
            {
                ctx.BeginFigure(new Point(topX, topY), true, true);
                ctx.QuadraticBezierTo(new Point(ctrl.X, ctrl.Y - 9), end, true, true);
                ctx.QuadraticBezierTo(new Point(ctrl.X, ctrl.Y + 7), new Point(topX, topY), true, true);
            }
            leaf.Freeze();
            dc.DrawGeometry(dark, null, leaf);
        }
    }
}
