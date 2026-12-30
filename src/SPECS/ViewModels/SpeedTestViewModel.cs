using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using Specs.Controls;
using Specs.Models;
using Specs.Services;

namespace Specs.ViewModels;

/// <summary>Serie simple para los gráficos de la prueba de velocidad.</summary>
public sealed class SimpleSeries : IChartSeries
{
    private readonly List<double> _v = new();
    public SimpleSeries(string name, string colorKey) { Name = name; ColorKey = colorKey; }
    public string Name { get; }
    public string ColorKey { get; }
    public IReadOnlyList<double> Values => _v;
    public int Count => _v.Count;
    public void Add(double v) => _v.Add(v);
    public void Clear() => _v.Clear();
}

/// <summary>Calificación orientativa para un uso («Juegos online: Excelente»).</summary>
public sealed record SpeedRating(string Use, string Grade, string Detail, Severity Severity);

/// <summary>Una fila del historial de pruebas.</summary>
public sealed record SpeedHistoryRow(string Date, string Down, string Up, string Ping, string Server, string Connection);

/// <summary>Sección Red → Prueba de velocidad (Cloudflare).</summary>
public sealed class SpeedTestViewModel : ObservableObject
{
    private CancellationTokenSource? _cts;
    private bool _running, _hasResult, _hasHistory, _isMetered, _blocked;
    private string _partial = "";
    private string _phase = "", _down = "—", _up = "—", _ping = "—", _jitter = "—", _loadedDown = "—", _loadedUp = "—";
    private string _bloatText = "", _server = "", _connection = "", _data = "", _planText = "", _hint = "", _error = "", _gameTime = "";
    private Severity _bloatSeverity;
    private double _gauge, _gaugeMax = 100, _fraction;
    private int _version;

    public SpeedTestViewModel()
    {
        StartCommand = new RelayCommand(Start, () => !IsRunning);
        CancelCommand = new RelayCommand(() => _cts?.Cancel(), () => IsRunning);
        ClearHistoryCommand = new RelayCommand(() =>
        {
            if (Msg.Show("¿Borrar el historial de pruebas de velocidad?", "SPECS OPTIMUS", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            SpeedTestHistory.Clear(); RefreshHistory();
        });
        RefreshHistory();
        if (SpeedTestHistory.Items.LastOrDefault() is { } last) Show(last);
        CheckConnection();
    }

    public RelayCommand StartCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand ClearHistoryCommand { get; }
    /// <summary>Abre la prueba oficial en el navegador (sirve siempre, aunque Cloudflare rechace la del programa).</summary>
    public RelayCommand OpenSiteCommand { get; } = new(() =>
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://speed.cloudflare.com/") { UseShellExecute = true }); }
        catch (Exception ex) { Specs.Core.Log.Warn($"Abrir speed.cloudflare.com: {ex.Message}"); }
    });
    /// <summary>Cloudflare rechazó la prueba: se ofrece hacerla en su sitio.</summary>
    public bool IsBlocked { get => _blocked; private set => Set(ref _blocked, value); }
    /// <summary>Aviso cuando Cloudflare cortó la prueba a mitad de camino.</summary>
    public string PartialText { get => _partial; private set => Set(ref _partial, value); }

    public bool IsRunning
    {
        get => _running;
        private set { if (Set(ref _running, value)) { StartCommand.RaiseCanExecuteChanged(); CancelCommand.RaiseCanExecuteChanged(); OnPropertyChanged(nameof(IsIdle)); } }
    }
    public bool IsIdle => !IsRunning;
    public string Phase { get => _phase; private set => Set(ref _phase, value); }
    public double Fraction { get => _fraction; private set => Set(ref _fraction, value); }
    /// <summary>Velocidad del momento (velocímetro).</summary>
    public double Gauge { get => _gauge; private set => Set(ref _gauge, value); }
    public string GaugeText => IsRunning && Gauge > 0 ? $"{Gauge:0.#}" : HasResult ? Down : "—";
    public double GaugeMax { get => _gaugeMax; private set => Set(ref _gaugeMax, value); }
    public string GaugeCaption { get; private set; } = "Mbps";

    public bool HasResult { get => _hasResult; private set => Set(ref _hasResult, value); }
    public string Down { get => _down; private set => Set(ref _down, value); }
    public string Up { get => _up; private set => Set(ref _up, value); }
    public string Ping { get => _ping; private set => Set(ref _ping, value); }
    public string Jitter { get => _jitter; private set => Set(ref _jitter, value); }
    public string LoadedDown { get => _loadedDown; private set => Set(ref _loadedDown, value); }
    public string LoadedUp { get => _loadedUp; private set => Set(ref _loadedUp, value); }
    public string BloatText { get => _bloatText; private set => Set(ref _bloatText, value); }
    public Severity BloatSeverity { get => _bloatSeverity; private set => Set(ref _bloatSeverity, value); }
    public string Server { get => _server; private set => Set(ref _server, value); }
    public string ConnectionText { get => _connection; private set => Set(ref _connection, value); }
    public string DataText { get => _data; private set => Set(ref _data, value); }
    public string PlanText { get => _planText; private set => Set(ref _planText, value); }
    /// <summary>Consejo según el resultado (Wi-Fi, enlace de la placa de red…).</summary>
    public string Hint { get => _hint; private set => Set(ref _hint, value); }
    public string Error { get => _error; private set => Set(ref _error, value); }
    public string GameDownloadText { get => _gameTime; private set => Set(ref _gameTime, value); }
    public bool IsMetered { get => _isMetered; private set => Set(ref _isMetered, value); }
    public ObservableCollection<SpeedRating> Ratings { get; } = new();

    /// <summary>Prueba corta: menos datos (útil con datos del celular).</summary>
    public bool ShortTest
    {
        get => AppSettings.Current.SpeedTestShort;
        set { AppSettings.Current.SpeedTestShort = value; AppSettings.Current.Save(); OnPropertyChanged(); }
    }
    /// <summary>Velocidad contratada (Mbps, 0 = sin cargar).</summary>
    public double PlanDown
    {
        get => AppSettings.Current.SpeedPlanDown;
        set { AppSettings.Current.SpeedPlanDown = Math.Max(0, value); AppSettings.Current.Save(); OnPropertyChanged(); if (SpeedTestHistory.Items.LastOrDefault() is { } l) Show(l); }
    }
    public double PlanUp
    {
        get => AppSettings.Current.SpeedPlanUp;
        set { AppSettings.Current.SpeedPlanUp = Math.Max(0, value); AppSettings.Current.Save(); OnPropertyChanged(); if (SpeedTestHistory.Items.LastOrDefault() is { } l) Show(l); }
    }

    // gráfico en vivo de la prueba y gráfico del historial
    public SimpleSeries LiveDown { get; } = new("Bajada", "Chart1Brush");
    public SimpleSeries LiveUp { get; } = new("Subida", "Chart2Brush");
    public IReadOnlyList<SimpleSeries> LiveSeries => new[] { LiveDown, LiveUp };
    public SimpleSeries HistDown { get; } = new("Bajada", "Chart1Brush");
    public SimpleSeries HistUp { get; } = new("Subida", "Chart2Brush");
    public IReadOnlyList<SimpleSeries> HistorySeries => new[] { HistDown, HistUp };
    public int Version { get => _version; private set => Set(ref _version, value); }
    public ObservableCollection<SpeedHistoryRow> History { get; } = new();
    public bool HasHistory { get => _hasHistory; private set => Set(ref _hasHistory, value); }

    private void CheckConnection()
    {
        Task.Run(() => (SpeedTestService.CurrentLink(), SpeedTestService.IsMetered())).ContinueWith(t =>
        {
            if (t.IsFaulted) return;
            var (link, metered) = t.Result;
            if (!IsRunning && !HasResult && link is not null) ConnectionText = link.Text;
            IsMetered = metered == true;
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    private async void Start()
    {
        if (IsRunning) return;
        var metered = SpeedTestService.IsMetered();
        IsMetered = metered == true;
        if (metered == true && !ShortTest &&
            Msg.Show("Windows marca esta conexión como de uso medido (por ejemplo, datos del celular). Una prueba completa puede gastar cientos de MB.\n\n¿Hacer la prueba corta, que usa menos datos?",
                "SPECS OPTIMUS", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            ShortTest = true;

        _cts = new CancellationTokenSource();
        IsRunning = true;
        Error = "";
        IsBlocked = false;
        LiveDown.Clear(); LiveUp.Clear(); Version++;
        GaugeMax = 100; Gauge = 0; Fraction = 0;
        var link = await Task.Run(SpeedTestService.CurrentLink);
        var progress = new Progress<SpeedTestProgress>(p =>
        {
            Phase = Specs.Core.L.T(p.Phase);
            Fraction = p.Fraction;
            if (p.PingMs is { } pm && !p.Upload && p.CurrentMbps == 0) Ping = $"{pm:0} ms";
            if (p.CurrentMbps > 0)
            {
                Gauge = p.CurrentMbps;
                // la escala del velocímetro crece sola: 100, 250, 500, 1000… Mbps
                double need = Gauge / 0.9;
                if (need > GaugeMax) GaugeMax = new double[] { 100, 250, 500, 1000, 2500, 5000, 10000 }.FirstOrDefault(x => x >= need, 10000);
                GaugeCaption = p.Upload ? "SUBIDA · Mbps" : "BAJADA · Mbps";
                OnPropertyChanged(nameof(GaugeCaption));
                (p.Upload ? LiveUp : LiveDown).Add(p.CurrentMbps);
                Version++;
            }
            OnPropertyChanged(nameof(GaugeText));
        });
        try
        {
            var svc = new SpeedTestService();
            var r = await svc.RunAsync(ShortTest, progress, _cts.Token);
            r.Connection = link?.Text ?? "";
            SpeedTestHistory.Add(r);
            Show(r, link);
            RefreshHistory();
            ResultAdded?.Invoke(r);
        }
        catch (OperationCanceledException) { Phase = Specs.Core.L.T("Prueba cancelada."); }
        catch (SpeedTestBlockedException ex)
        {
            Specs.Core.Log.Warn($"Speed test rechazado por Cloudflare: {ex.Message}");
            IsBlocked = true;
            Phase = "";
            Error = ex.Status == 429
                ? Specs.Core.L.T("Cloudflare pidió esperar antes de hacer otra prueba (error 429). Probá de nuevo en unos minutos.")
                : Specs.Core.L.F("Cloudflare no aceptó la prueba desde este programa (error {0}). Cloudflare está restringiendo el uso de sus servidores de prueba fuera de su sitio web: mientras tanto, podés hacerla en speed.cloudflare.com desde el navegador.", ex.Status);
        }
        catch (Exception ex)
        {
            Specs.Core.Log.Warn($"Speed test: {ex}");
            Error = Specs.Core.L.T("No se pudo completar la prueba con el servidor de Cloudflare. Revisá que haya conexión a internet y que ningún firewall o antivirus bloquee a SPECS OPTIMUS.");
            Phase = "";
        }
        finally
        {
            Gauge = 0;
            IsRunning = false;
            OnPropertyChanged(nameof(GaugeText));
            _cts.Dispose(); _cts = null;
        }
    }

    /// <summary>Avisa una prueba nueva (la sección Red la suma a sus datos y a los informes).</summary>
    public static event Action<SpeedTestResult>? ResultAdded;

    private static string Mbps(double v) => v >= 100 ? $"{v:0} Mbps" : $"{v:0.0} Mbps";

    private void Show(SpeedTestResult r, LinkInfo? link = null)
    {
        HasResult = true;
        Down = Mbps(r.DownMbps); Up = Mbps(r.UpMbps);
        Ping = $"{r.PingMs:0} ms"; Jitter = $"{r.JitterMs:0.0} ms";
        LoadedDown = r.DownLoadedMs > 0 ? $"{r.DownLoadedMs:0} ms" : "—";
        LoadedUp = r.UpLoadedMs > 0 ? $"{r.UpLoadedMs:0} ms" : "—";
        Server = string.Join(" · ", new[] { r.Server, r.Provider }.Where(x => x.Length > 0));
        ConnectionText = r.Connection;
        DataText = Specs.Core.L.F("{0:0} MB usados · {1:g}", r.DataMb, r.Date);
        PartialText = r.Partial ? Specs.Core.L.T("Resultado parcial: Cloudflare cortó la prueba antes de terminar y se calculó con lo que alcanzó a medir.") : "";
        Phase = IsRunning ? Phase : "";

        // latencia con la línea cargada: lo que se siente como lag cuando alguien descarga o sube algo
        double bloat = r.Bloat;
        (string grade, Severity sev) = bloat switch
        {
            <= 5 => ("excelente", Severity.Good),
            <= 30 => ("buena", Severity.Good),
            <= 60 => ("regular", Severity.Warning),
            <= 200 => ("mala", Severity.Critical),
            _ => ("muy mala", Severity.Critical),
        };
        BloatText = r.DownLoadedMs <= 0 && r.UpLoadedMs <= 0 ? "" :
            Specs.Core.L.F("Con la línea cargada la latencia sube {0:0} ms: estabilidad {1}.", bloat, Specs.Core.L.T(grade)) +
            (bloat > 60 ? " " + Specs.Core.L.T("Las descargas y los streams de otros equipos pueden darte lag en los juegos; activar SQM o QoS en el router suele mejorarlo.") : "");
        BloatSeverity = sev;

        Ratings.Clear();
        double lat = r.PingMs, jit = r.JitterMs;
        Ratings.Add(lat <= 30 && jit <= 10 && bloat <= 30 ? new SpeedRating("Juegos online", "Excelente", "Latencia baja y estable.", Severity.Good)
            : lat <= 60 && jit <= 20 && bloat <= 100 ? new SpeedRating("Juegos online", "Buena", "Jugable sin problemas en la mayoría de los juegos.", Severity.Good)
            : lat <= 100 ? new SpeedRating("Juegos online", "Regular", "Puede haber lag en juegos competitivos.", Severity.Warning)
            : new SpeedRating("Juegos online", "Mala", "Latencia alta: vas a notar lag.", Severity.Critical));
        Ratings.Add(r.UpMbps >= 10 && r.DownMbps >= 10 && lat <= 50 && jit <= 15 ? new SpeedRating("Videollamadas", "Excelente", "Video en HD sin cortes.", Severity.Good)
            : r.UpMbps >= 3 && r.DownMbps >= 3 && lat <= 100 && jit <= 30 ? new SpeedRating("Videollamadas", "Buena", "Video fluido.", Severity.Good)
            : r.UpMbps >= 1.5 ? new SpeedRating("Videollamadas", "Regular", "Puede bajar la calidad del video.", Severity.Warning)
            : new SpeedRating("Videollamadas", "Mala", "La subida no alcanza para enviar video.", Severity.Critical));
        Ratings.Add(r.DownMbps >= 25 ? new SpeedRating("Streaming de video", "Excelente", "Alcanza para 4K.", Severity.Good)
            : r.DownMbps >= 10 ? new SpeedRating("Streaming de video", "Buena", "Full HD sin cortes.", Severity.Good)
            : r.DownMbps >= 5 ? new SpeedRating("Streaming de video", "Regular", "HD; el 4K se va a cortar.", Severity.Warning)
            : new SpeedRating("Streaming de video", "Mala", "Sólo calidad baja.", Severity.Critical));
        Ratings.Add(r.UpMbps >= 10 ? new SpeedRating("Transmitir en vivo", "Excelente", "Alcanza para 1080p a 60 cuadros.", Severity.Good)
            : r.UpMbps >= 6 ? new SpeedRating("Transmitir en vivo", "Buena", "Alcanza para 1080p o 720p a 60 cuadros.", Severity.Good)
            : r.UpMbps >= 3 ? new SpeedRating("Transmitir en vivo", "Regular", "Alcanza para 720p.", Severity.Warning)
            : new SpeedRating("Transmitir en vivo", "Mala", "La subida no alcanza para transmitir.", Severity.Critical));

        // cuánto tarda en bajar un juego de 50 GB (con la velocidad medida)
        if (r.DownMbps > 0)
        {
            var t = TimeSpan.FromSeconds(50.0 * 8 * 1000 / r.DownMbps);
            GameDownloadText = t.TotalHours >= 1
                ? Specs.Core.L.F("Un juego de 50 GB tardaría unas {0:0} h {1:00} min en bajar.", Math.Floor(t.TotalHours), t.Minutes)
                : Specs.Core.L.F("Un juego de 50 GB tardaría unos {0:0} min en bajar.", Math.Max(1, t.TotalMinutes));
        }

        // comparación con el plan contratado
        var parts = new List<string>();
        if (PlanDown > 0) parts.Add(Specs.Core.L.F("{0:0} % de la bajada", r.DownMbps / PlanDown * 100));
        if (PlanUp > 0) parts.Add(Specs.Core.L.F("{0:0} % de la subida", r.UpMbps / PlanUp * 100));
        PlanText = parts.Count == 0 ? "" : Specs.Core.L.F("Recibís el {0} contratada.", string.Join(Specs.Core.L.T(" y el "), parts));

        // consejos: Wi-Fi, enlace de la placa de red
        var hints = new List<string>();
        bool wifi = r.Connection.StartsWith("Wi-Fi", StringComparison.OrdinalIgnoreCase);
        double ratio = PlanDown > 0 ? r.DownMbps / PlanDown : 1;
        if (wifi && ratio < 0.7)
            hints.Add(Specs.Core.L.T("Por Wi-Fi es normal recibir menos de lo contratado: para medir la línea, repetí la prueba con un cable de red."));
        if (link is { LinkMbps: > 0 } l && PlanDown > 0 && l.LinkMbps < PlanDown)
            hints.Add(Specs.Core.L.F("La placa de red está conectada a {0:N0} Mbps, menos que los {1:N0} contratados: revisá el cable (tiene que ser categoría 5e o superior) o el puerto del router.", l.LinkMbps, PlanDown));
        if (link is { WifiSignal: < 50 })
            hints.Add(Specs.Core.L.T("La señal Wi-Fi es débil: acercate al router o usá la banda de 5 GHz."));
        Hint = string.Join(" ", hints);
    }

    private void RefreshHistory()
    {
        History.Clear();
        HistDown.Clear(); HistUp.Clear();
        foreach (var r in SpeedTestHistory.Items.OrderByDescending(x => x.Date).Take(30))
            History.Add(new SpeedHistoryRow(r.Date.ToString("g", Specs.Core.L.Culture), Mbps(r.DownMbps), Mbps(r.UpMbps), $"{r.PingMs:0} ms",
                r.Server, r.Connection));
        foreach (var r in SpeedTestHistory.Items.TakeLast(30)) { HistDown.Add(r.DownMbps); HistUp.Add(r.UpMbps); }
        HasHistory = History.Count > 0;
        OnPropertyChanged(nameof(HistoryMax));
        Version++;
    }

    /// <summary>Escala del gráfico del historial.</summary>
    public double HistoryMax => Math.Max(10, SpeedTestHistory.Items.Select(r => Math.Max(r.DownMbps, r.UpMbps)).DefaultIfEmpty(0).Max() * 1.15);

    /// <summary>Grupo de datos con la última prueba (para la sección Red y los informes).</summary>
    public static InfoGroup? LastResultGroup()
    {
        if (SpeedTestHistory.Items.LastOrDefault() is not { } r) return null;
        var g = new InfoGroup("Prueba de velocidad (última)", "");
        g.Add("Fecha", r.Date.ToString("g", Specs.Core.L.Culture));
        g.Add("Bajada", Mbps(r.DownMbps));
        g.Add("Subida", Mbps(r.UpMbps));
        g.Add("Latencia", $"{r.PingMs:0} ms");
        g.Add("Jitter", $"{r.JitterMs:0.0} ms");
        if (r.DownLoadedMs > 0 || r.UpLoadedMs > 0) g.Add("Latencia con carga", $"{r.DownLoadedMs:0} / {r.UpLoadedMs:0} ms");
        if (r.Server.Length > 0) g.Add("Servidor (Cloudflare)", r.Server);
        if (r.Provider.Length > 0) g.Add("Proveedor", r.Provider);
        if (r.Connection.Length > 0) g.Add("Conexión", r.Connection);
        return g;
    }
}

/// <summary>Sección Red: datos de los adaptadores más la prueba de velocidad.</summary>
public sealed class NetworkSectionViewModel : SectionViewModel
{
    public NetworkSectionViewModel(string title, string glyph, string subtitle) : base(title, glyph, subtitle)
    {
        SpeedTestViewModel.ResultAdded += _ =>
        {
            if (SpeedTestViewModel.LastResultGroup() is not { } g) return;
            var old = Groups.FirstOrDefault(x => x.Title == g.Title);
            int at = old is null ? Math.Min(1, Groups.Count) : Groups.IndexOf(old);
            if (old is not null) Groups.Remove(old);
            Groups.Insert(at, g);
        };
    }

}

/// <summary>Sistema → Red: pestañas «Información» y «Speed test», igual que Sistema → Windows.</summary>
public sealed class NetworkHubViewModel : ObservableObject
{
    private string _tab = "Información";
    private object? _speed, _diag;
    public NetworkHubViewModel(SectionViewModel section) { Section = section; }
    public SectionViewModel Section { get; }
    /// <summary>Se crea al abrir la pestaña (no se conecta a nada hasta que se inicia la prueba).</summary>
    public object? SpeedTest { get => _speed; private set => Set(ref _speed, value); }
    /// <summary>Se crea al abrir la pestaña; la prueba sigue aunque se cambie de sección.</summary>
    public object? Diagnostics { get => _diag; private set => Set(ref _diag, value); }
    public string[] Tabs { get; } = { "Información", "Speed test", "Diagnóstico" };
    public string Tab
    {
        get => _tab;
        set
        {
            if (value is null || !Set(ref _tab, value)) return;
            if (value == "Speed test") SpeedTest ??= SafeMode.Active && !SafeMode.Network
                ? NotInSafeModeViewModel.SpeedTestWithoutNetwork : new SpeedTestViewModel();
            if (value == "Diagnóstico") Diagnostics ??= SafeMode.Active && !SafeMode.Network
                ? NotInSafeModeViewModel.DiagnosisWithoutNetwork : new NetDiagViewModel();
        }
    }
}
