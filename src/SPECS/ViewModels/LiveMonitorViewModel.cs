using System.Collections.ObjectModel;
using System.Windows.Threading;
using Specs.Controls;
using Specs.Core;
using Specs.Services;

namespace Specs.ViewModels;

public sealed class LiveSeries : ObservableObject, IChartSeries
{
    private const int Capacity = 120;
    private readonly double[] _values = new double[Capacity];
    private int _count;
    private string _current = "—";
    private double _currentValue;

    public string Name { get; init; } = "";
    /// <summary>Letra de unidad para las series de disco (vacía en las demás).</summary>
    public string Letter { get; init; } = "";
    public string ColorKey { get; init; } = "Chart1Brush";
    public string Current { get => _current; set => Set(ref _current, value); }
    public double CurrentValue { get => _currentValue; private set => Set(ref _currentValue, value); }
    public double Max { get; set; } = 100;
    public bool AutoScale { get; init; }
    public string Unit { get; init; } = "%";

    public IReadOnlyList<double> Values => _values;
    public IReadOnlyList<LiveSeries> SingleList => _single ??= new[] { this };
    private LiveSeries[]? _single;
    public int Count => _count;

    public string Stats
    {
        get
        {
            if (_count == 0) return "mín —  ·  prom —  ·  máx —";
            var span = _values.AsSpan(Capacity - _count);
            double min = double.MaxValue, max = double.MinValue, sum = 0;
            foreach (var v in span) { min = Math.Min(min, v); max = Math.Max(max, v); sum += v; }
            return L.F("mín {0:0.#}  ·  prom {1:0.#}  ·  máx {2:0.#} {3}", min, sum / _count, max, Unit);
        }
    }

    public void Push(double v, string display)
    {
        if (_count < Capacity) _count++;
        Array.Copy(_values, 1, _values, 0, Capacity - 1);
        _values[^1] = v;
        if (AutoScale) Max = Math.Max(1, _values.Max() * 1.2);
        Current = display;
        CurrentValue = v;
        OnPropertyChanged(nameof(Values));
        OnPropertyChanged(nameof(Stats));
        OnPropertyChanged(nameof(Version));
    }

    private int _version;
    public int Version => ++_version;
}

/// <summary>
/// Cuánto necesita quien se suscribe: <see cref="Full"/> es una pantalla que muestra todo; <see cref="Background"/> es algo
/// que sólo registra o avisa (alertas, historial) y se conforma con una muestra liviana cada 5 segundos.
/// </summary>
public enum LiveNeed { Background, Full }

/// <summary>Muestreo periódico de CPU, RAM, disco, GPU, red y temperaturas. Lo usan el Panel y el Monitor en vivo.</summary>
public sealed class LiveMonitorViewModel : ObservableObject, IDisposable
{
    private readonly LiveMonitorService? _service;   // null si no se pudo iniciar
    private readonly DispatcherTimer _timer;
    private readonly Dictionary<object, LiveNeed> _subscribers = new();
    private bool _light;
    /// <summary>Cada lectura, en el hilo de la interfaz: la usan las alertas y el historial.</summary>
    public event Action<LiveSample>? Sampled;
    private bool _paused;
    private int _tick;

    public LiveSeries Cpu { get; } = new() { Name = "CPU", ColorKey = "Chart1Brush" };
    public LiveSeries Ram { get; } = new() { Name = "RAM", ColorKey = "Chart2Brush" };
    public LiveSeries Disk { get; } = new() { Name = "Disco (total)", ColorKey = "Chart3Brush" };

    /// <summary>Una serie de actividad por unidad (C:, D:, …).</summary>
    public System.Collections.ObjectModel.ObservableCollection<LiveSeries> DriveSeries { get; } = new();

    /// <summary>Reordena las series de disco según el criterio elegido en Almacenamiento.</summary>
    public void SortDrives(string mode)
    {
        var sorted = DriveSort.Apply(DriveSeries.ToList(), mode, d => d.Letter,
            d => DriveInfo.TryGetValue(d.Letter, out var i) ? i.Size : 0,
            d => DriveInfo.TryGetValue(d.Letter, out var i) ? i.Health : -1).ToList();
        for (int i = 0; i < sorted.Count; i++)
        {
            int cur = DriveSeries.IndexOf(sorted[i]);
            if (cur != i) DriveSeries.Move(cur, i);
        }
    }

    public LiveSeries? DriveSeriesFor(string letter) => DriveSeries.FirstOrDefault(d => d.Letter == letter);

    /// <summary>Datos para ordenar las unidades: tamaño y salud (los carga el análisis de almacenamiento).</summary>
    public Dictionary<string, (ulong Size, double Health, string Label)> DriveInfo { get; } = new();
    public LiveSeries Gpu { get; } = new() { Name = "GPU", ColorKey = "Chart4Brush" };
    public LiveSeries NetDown { get; } = new() { Name = "Descarga", ColorKey = "Chart1Brush", AutoScale = true, Unit = "Mbps" };
    public LiveSeries NetUp { get; } = new() { Name = "Subida", ColorKey = "Chart2Brush", AutoScale = true, Unit = "Mbps" };
    public LiveSeries CpuTempSeries { get; } = new() { Name = "CPU °C", ColorKey = "Chart3Brush", Unit = "°C" };
    public LiveSeries GpuTempSeries { get; } = new() { Name = "GPU °C", ColorKey = "Chart4Brush", Unit = "°C" };

    public IReadOnlyList<LiveSeries> UsageSeries { get; }
    public IReadOnlyList<LiveSeries> NetworkSeries { get; }
    public IReadOnlyList<LiveSeries> TempSeries { get; }

    private int _version;
    public int Version { get => _version; private set => Set(ref _version, value); }

    private string _cpuTemp = "—", _gpuTemp = "—", _battery = "—";
    private double _cpuTempValue, _gpuTempValue, _batteryValue;
    private bool _hasGpu, _hasBattery;
    public string CpuTemp { get => _cpuTemp; set => Set(ref _cpuTemp, value); }
    public string GpuTemp { get => _gpuTemp; set => Set(ref _gpuTemp, value); }
    public string Battery { get => _battery; set => Set(ref _battery, value); }
    public double CpuTempValue { get => _cpuTempValue; set => Set(ref _cpuTempValue, value); }
    public double GpuTempValue { get => _gpuTempValue; set => Set(ref _gpuTempValue, value); }
    public double BatteryValue { get => _batteryValue; set => Set(ref _batteryValue, value); }
    public bool HasGpu { get => _hasGpu; set => Set(ref _hasGpu, value); }
    public bool HasBattery { get => _hasBattery; set => Set(ref _hasBattery, value); }
    /// <summary>Temperatura de cada núcleo (o de cada CCD en AMD), al estilo de SpeedFan.</summary>
    public ObservableCollection<CoreTempItem> CoreTemps { get; } = new();
    private bool _hasCoreTemps;
    private string _coreSummary = "", _cpuTempMissing = "";
    public bool HasCoreTemps { get => _hasCoreTemps; set => Set(ref _hasCoreTemps, value); }
    public string CoreTempSummary { get => _coreSummary; set => Set(ref _coreSummary, value); }
    /// <summary>Qué falta para leer la temperatura real: "", "pawnio", "admin" u "other".</summary>
    public string CpuTempMissing
    {
        get => _cpuTempMissing;
        set { if (Set(ref _cpuTempMissing, value)) { OnPropertyChanged(nameof(NeedsPawnIo)); OnPropertyChanged(nameof(NeedsAdmin)); } }
    }
    // En modo seguro los controladores no se cargan: no se sugiere instalar ni elevar nada.
    public bool NeedsPawnIo => _cpuTempMissing == "pawnio" && !SafeMode.Active;
    public bool NeedsAdmin => _cpuTempMissing == "admin" && !SafeMode.Active;
    public RelayCommand OpenPawnIoCommand { get; } = new(() => DriverService.Open("https://pawnio.eu/"));
    /// <summary>Ventana con las opciones para ver la temperatura: PawnIO o, si no se instala, Core Temp.</summary>
    public RelayCommand CpuTempHelpCommand { get; } = new(Views.CpuTempHelpWindow.ShowHelp);

    /// <summary>Desglose por núcleo: uso (de cada hilo) y temperatura.</summary>
    public ObservableCollection<CoreItem> Cores { get; } = new();
    private bool _hasCores, _hasPerCoreTemps;
    private string _coresSummary = "";
    public bool HasCores { get => _hasCores; set => Set(ref _hasCores, value); }
    /// <summary>true si el procesador informa la temperatura núcleo por núcleo (Intel).</summary>
    public bool HasPerCoreTemps { get => _hasPerCoreTemps; set => Set(ref _hasPerCoreTemps, value); }
    public string CoresSummary { get => _coresSummary; set => Set(ref _coresSummary, value); }

    private void UpdateCores(List<CoreReading> cores)
    {
        if (cores.Count == 0) { if (Cores.Count > 0) Cores.Clear(); HasCores = false; CoresSummary = ""; return; }
        if (Cores.Count != cores.Count || Cores.Where((c, i) => c.Name != cores[i].Name).Any())
        {
            Cores.Clear();
            foreach (var c in cores) Cores.Add(new CoreItem(c.Name, c.Short));
        }
        for (int i = 0; i < cores.Count; i++) Cores[i].Push(cores[i]);
        HasCores = true;
        HasPerCoreTemps = cores.Any(c => c.Temp is not null);
        int threads = cores.Sum(c => Math.Max(1, c.Threads.Count));
        var busiest = cores.MaxBy(c => c.Load)!;
        CoresSummary = L.F("{0} núcleos · {1} hilos · el más usado: {2} ({3:0} %)", cores.Count, threads, busiest.Name, busiest.Load);
    }

    private void UpdateCoreTemps(List<(string Name, float Value, int Order)> cores)
    {
        if (cores.Count == 0) { if (CoreTemps.Count > 0) CoreTemps.Clear(); HasCoreTemps = false; CoreTempSummary = ""; return; }
        if (CoreTemps.Count != cores.Count || CoreTemps.Where((c, i) => c.Name != cores[i].Name).Any())
        {
            CoreTemps.Clear();
            foreach (var c in cores) CoreTemps.Add(new CoreTempItem(c.Name));
        }
        for (int i = 0; i < cores.Count; i++) CoreTemps[i].Push(cores[i].Value);
        HasCoreTemps = true;
        double max = cores.Max(c => c.Value), min = cores.Min(c => c.Value), avg = cores.Average(c => c.Value);
        var hot = cores.First(c => c.Value == max);
        CoreTempSummary = L.F("Más caliente: {0} ({1:0} °C) · promedio {2:0} °C · diferencia entre núcleos {3:0} °C", hot.Name, max, avg, max - min);
    }

    // ------------------------------------------------------------ placas de video: temperatura por zona
    /// <summary>Cada placa de video (primero las dedicadas).</summary>
    public ObservableCollection<GpuCardItem> Gpus { get; } = new();
    private GpuCardItem? _primaryGpu;
    private bool _hasGpuCards;
    private string _otherGpus = "";
    /// <summary>La placa principal: la dedicada si hay, si no la integrada.</summary>
    public GpuCardItem? PrimaryGpu { get => _primaryGpu; private set => Set(ref _primaryGpu, value); }
    public bool HasGpuCards { get => _hasGpuCards; private set => Set(ref _hasGpuCards, value); }
    /// <summary>Las demás placas del equipo, en una línea («También: …»).</summary>
    public string OtherGpusText { get => _otherGpus; private set => Set(ref _otherGpus, value); }

    private List<GpuReading> _lastGpus = new();
    private bool _hasBothGpuKinds;
    /// <summary>Hay placa dedicada y también gráficos integrados (sólo entonces se ofrece mostrar u ocultar la integrada).</summary>
    public bool HasBothGpuKinds { get => _hasBothGpuKinds; private set => Set(ref _hasBothGpuKinds, value); }
    /// <summary>Mostrar los gráficos integrados aunque haya placa dedicada (apagado por defecto).</summary>
    public bool ShowIntegratedGpu
    {
        get => AppSettings.Current.ShowIntegratedGpu;
        set
        {
            if (AppSettings.Current.ShowIntegratedGpu == value) return;
            AppSettings.Current.ShowIntegratedGpu = value; AppSettings.Current.Save();
            OnPropertyChanged();
            UpdateGpus(_lastGpus);
        }
    }
    private bool _shownIntegrated;

    private void UpdateGpus(List<GpuReading> all)
    {
        _lastGpus = all;
        HasBothGpuKinds = all.Any(g => g.Integrated) && all.Any(g => !g.Integrated);
        bool showIntegrated = AppSettings.Current.ShowIntegratedGpu;
        if (showIntegrated != _shownIntegrated) { _shownIntegrated = showIntegrated; OnPropertyChanged(nameof(ShowIntegratedGpu)); }
        // con placa dedicada, la integrada se oculta salvo que se pida verla: su temperatura repite la del procesador
        var gpus = HasBothGpuKinds && !showIntegrated ? all.Where(g => !g.Integrated).ToList() : all;
        if (gpus.Count == 0) { if (Gpus.Count > 0) Gpus.Clear(); PrimaryGpu = null; HasGpuCards = false; OtherGpusText = ""; return; }
        if (!Gpus.Select(g => g.Id).SequenceEqual(gpus.Select(g => g.Id)))
        {
            Gpus.Clear();
            foreach (var g in gpus) Gpus.Add(new GpuCardItem(g));
        }
        for (int i = 0; i < gpus.Count; i++) Gpus[i].Push(gpus[i]);
        PrimaryGpu = Gpus[0];
        HasGpuCards = true;
        OtherGpusText = Gpus.Count > 1
            ? L.T("También: ") + string.Join(" · ", Gpus.Skip(1).Select(g => $"{g.Name} ({L.T(g.IsIntegrated ? "integrada" : "dedicada")}): {g.GeneralText}"))
            : "";
    }

    private string _cpuTempHint = "";
    /// <summary>Qué falta para leer la temperatura real del procesador ("" si se está leyendo).</summary>
    public string CpuTempHint { get => _cpuTempHint; set => Set(ref _cpuTempHint, value); }

    public int[] IntervalOptions { get; } = { 1, 2, 5 };

    public int IntervalSeconds
    {
        get => AppSettings.Current.LiveIntervalSeconds;
        set
        {
            if (value < 1) value = 1;
            AppSettings.Current.LiveIntervalSeconds = value;
            AppSettings.Current.Save();
            ApplyInterval();
            OnPropertyChanged();
            OnPropertyChanged(nameof(SubtitleText));
        }
    }

    public bool IsPaused
    {
        get => _paused;
        set { if (Set(ref _paused, value)) { OnPropertyChanged(nameof(PauseText)); OnPropertyChanged(nameof(SubtitleText)); } }
    }

    public string PauseText => IsPaused ? "▶  Reanudar" : "❚❚  Pausar";
    public string SubtitleText => IsPaused ? "En pausa" : L.F("Actualizando cada {0} s · últimos 120 registros", IntervalSeconds);

    public RelayCommand TogglePauseCommand { get; }

    public LiveMonitorViewModel()
    {
        string[] keys = { "Chart1Brush", "Chart2Brush", "Chart3Brush", "Chart4Brush", "Chart5Brush" };
        int k = 0;
        try { _service = new(); }
        catch (Exception ex) { Log.Error("Live monitor failed", ex); }
        foreach (var letter in _service?.DriveLetters ?? Array.Empty<string>())
            DriveSeries.Add(new LiveSeries { Name = $"Disco {letter}", Letter = letter, ColorKey = keys[k++ % keys.Length] });
        UsageSeries = new[] { Cpu, Ram, Disk, Gpu };
        NetworkSeries = new[] { NetDown, NetUp };
        TempSeries = new[] { CpuTempSeries, GpuTempSeries };
        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(Math.Max(1, AppSettings.Current.LiveIntervalSeconds))
        };
        _timer.Tick += (_, _) => Tick();
        TogglePauseCommand = new RelayCommand(() => IsPaused = !IsPaused);
    }

    /// <summary>Cada vista que muestra datos en vivo se suscribe; el muestreo corre mientras haya alguien suscripto.</summary>
    public void Subscribe(object who, LiveNeed need = LiveNeed.Full)
    {
        _subscribers[who] = need;
        bool wasLight = _light;
        ApplyInterval();
        if (!_timer.IsEnabled) { _timer.Start(); Tick(); }
        else if (wasLight && !_light) Tick();   // vuelve a haber alguien mirando: datos completos ya
    }

    public void Unsubscribe(object who)
    {
        _subscribers.Remove(who);
        if (_subscribers.Count == 0) _timer.Stop();
        else ApplyInterval();
    }

    /// <summary>Con sólo suscriptores de segundo plano: muestra liviana cada 5 s.</summary>
    private void ApplyInterval()
    {
        _light = _subscribers.Count > 0 && _subscribers.Values.All(n => n == LiveNeed.Background);
        var interval = TimeSpan.FromSeconds(_light ? BackgroundSeconds : Math.Max(1, AppSettings.Current.LiveIntervalSeconds));
        if (_timer.Interval != interval) _timer.Interval = interval;
    }

    private const int BackgroundSeconds = 5;

    // Compatibilidad con el código anterior.
    public void Start() => Subscribe(this);
    public void Stop() => Unsubscribe(this);

    private int _busy;

    private void Tick()
    {
        if (_service is not { } service) return;
        // la pausa congela las pantallas, pero las alertas y el historial siguen
        bool paused = IsPaused;
        if (paused && !_subscribers.Values.Contains(LiveNeed.Background)) return;
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        bool light = _light || paused;
        Task.Run(() =>
        {
            try
            {
                var s = service.Sample(light);
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
                {
                    Sampled?.Invoke(s);
                    if (paused) return;
                    Cpu.Push(s.CpuPercent, $"{s.CpuPercent:0} %");
                    Ram.Push(s.RamPercent, $"{s.RamUsedGb:0.0} / {s.RamTotalGb:0.0} GB");
                    Disk.Push(s.DiskPercent, $"{s.DiskPercent:0} %");
                    foreach (var ds in DriveSeries)
                        if (s.DrivePercent.TryGetValue(ds.Letter, out var dp)) ds.Push(dp, $"{dp:0} %");
                    NetDown.Push(s.NetDownMbps, $"{s.NetDownMbps:0.0} Mbps");
                    NetUp.Push(s.NetUpMbps, $"{s.NetUpMbps:0.0} Mbps");
                    if (s.GpuPercent is { } g) { Gpu.Push(g, $"{g:0} %"); HasGpu = true; }
                    if (s.CpuTempC is { } ct) { CpuTempSeries.Push(ct, $"{ct:0} °C"); CpuTempValue = ct; CpuTempHint = ""; }
                    else { CpuTempValue = 0; CpuTempHint = SafeMode.Active ? "" : SensorService.Instance.CpuTempHint; }   // sin lectura real no se muestra un valor viejo
                    CpuTempMissing = SensorService.Instance.CpuTempMissing;
                    // la muestra liviana no trae núcleos, zonas ni batería: queda lo último que se vio
                    if (!s.Light)
                    {
                        UpdateCoreTemps(s.CoreTemps);
                        UpdateCores(s.Cores);
                        UpdateGpus(s.Gpus);
                    }
                    if (s.GpuTempC is { } gt) { GpuTempSeries.Push(gt, $"{gt:0} °C"); GpuTempValue = gt; }
                    CpuTemp = s.CpuTempC is { } a ? $"{a:0} °C" : "n/d";
                    GpuTemp = s.GpuTempC is { } b ? $"{b:0} °C" : "n/d";
                    if (s.Light) { Version = ++_tick; return; }
                    Battery = s.BatteryPercent is { } bat ? $"{bat} %" : "n/d";
                    BatteryValue = s.BatteryPercent ?? 0;
                    HasBattery = s.BatteryPercent is not null;
                    Version = ++_tick;
                });
            }
            catch (Exception ex) { Log.Warn($"Monitor tick: {ex.Message}"); }
            finally { Interlocked.Exchange(ref _busy, 0); }
        });
    }

    public void Dispose()
    {
        _timer.Stop();
        _service?.Dispose();
    }
}

/// <summary>Temperatura de un núcleo: actual, máxima desde que se abrió el monitor y su barra.</summary>
public sealed class CoreTempItem : ObservableObject
{
    public CoreTempItem(string name) => Name = name;
    public string Name { get; }
    private double _value, _max;
    public double Value { get => _value; private set => Set(ref _value, value); }
    public double Max { get => _max; private set => Set(ref _max, value); }
    public string Text => $"{Value:0} °C";
    public string MaxText => L.F("máx. {0:0}", Max);
    public void Push(double v)
    {
        Value = v;
        if (v > Max) Max = v;
        OnPropertyChanged(nameof(Text)); OnPropertyChanged(nameof(MaxText));
    }
}

/// <summary>Un núcleo en el desglose: uso, uso de cada hilo y temperatura (si se informa por núcleo).</summary>
public sealed class CoreItem : ObservableObject
{
    public CoreItem(string name, string shortName) { Name = name; Short = shortName; }
    public string Name { get; }
    /// <summary>Nombre corto para el widget («1», «P3», «E5»).</summary>
    public string Short { get; }
    public ObservableCollection<ThreadLoad> Threads { get; } = new();
    private double _load, _temp, _maxTemp;
    private bool _hasTemp;
    public double Load { get => _load; private set => Set(ref _load, value); }
    public double Temp { get => _temp; private set => Set(ref _temp, value); }
    public double MaxTemp { get => _maxTemp; private set => Set(ref _maxTemp, value); }
    public bool HasTemp { get => _hasTemp; private set => Set(ref _hasTemp, value); }
    public string LoadText => $"{Load:0} %";
    public string TempText => HasTemp ? $"{Temp:0} °C" : "—";
    public string TempShort => HasTemp ? $"{Temp:0}°" : "—";
    public string MaxText => HasTemp ? L.F("máx. {0:0}", MaxTemp) : "";
    public string ThreadsText => Threads.Count > 1 ? L.F("{0} hilos", Threads.Count) : L.T("1 hilo");
    public string Tip => HasTemp ? L.F("{0}: {1:0} °C · uso {2:0} %", Name, Temp, Load) : L.F("{0}: uso {1:0} %", Name, Load);

    public void Push(CoreReading r)
    {
        Load = r.Load;
        if (r.Temp is { } t) { Temp = t; HasTemp = true; if (t > MaxTemp) MaxTemp = t; }
        else HasTemp = false;
        if (Threads.Count != r.Threads.Count)
        {
            Threads.Clear();
            foreach (var _ in r.Threads) Threads.Add(new ThreadLoad());
            OnPropertyChanged(nameof(ThreadsText));
        }
        for (int i = 0; i < r.Threads.Count; i++) Threads[i].Value = r.Threads[i];
        OnPropertyChanged(nameof(LoadText)); OnPropertyChanged(nameof(TempText)); OnPropertyChanged(nameof(TempShort));
        OnPropertyChanged(nameof(MaxText)); OnPropertyChanged(nameof(Tip));
    }
}

/// <summary>Uso de un hilo (para las barritas del desglose).</summary>
public sealed class ThreadLoad : ObservableObject
{
    private double _value;
    public double Value { get => _value; set => Set(ref _value, value); }
}


/// <summary>Una zona de la placa de video (temperatura) o un motor de la GPU (uso), con su barra y su máximo.</summary>
public sealed class GpuZoneItem : ObservableObject, Specs.Controls.IHeatZone
{
    public GpuZoneItem(string key, string name, string shortName, string about, bool isTemp, double warn, double crit)
    { Key = key; Name = name; Short = shortName; About = about; IsTemp = isTemp; Warn = warn; Crit = crit; }
    public string Key { get; }
    public string Name { get; }
    public string Short { get; }
    /// <summary>Qué mide esta zona (para el globo de ayuda).</summary>
    public string About { get; }
    public bool IsTemp { get; }
    public double Warn { get; }
    public double Crit { get; }
    public double Maximum => IsTemp ? 110 : 100;
    private double _value, _max;
    private bool _has;
    public double Value { get => _value; private set => Set(ref _value, value); }
    public double Max { get => _max; private set => Set(ref _max, value); }
    public bool HasValue { get => _has; private set => Set(ref _has, value); }
    public string Text => !HasValue ? "—" : IsTemp ? $"{Value:0} °C" : $"{Value:0} %";
    public string ShortText => !HasValue ? "—" : IsTemp ? $"{Value:0}°" : $"{Value:0}%";
    public string MaxText => HasValue && IsTemp ? L.F("máx. {0:0}", Max) : "";
    public string Tip => About.Length > 0 ? $"{L.T(Name)}: {Text}\n{L.T(About)}" : $"{L.T(Name)}: {Text}";
    /// <summary>Color según los límites de esta zona (la memoria y el punto caliente aguantan más que el chip).</summary>
    public System.Windows.Media.Brush? Brush
    {
        get
        {
            var res = System.Windows.Application.Current?.Resources;
            if (res is null) return null;
            string key = !HasValue ? "TextDimBrush" : Value >= Crit ? "SevCriticalBrush" : Value >= Warn ? "SevWarningBrush" : "AccentBrush";
            return res[key] as System.Windows.Media.Brush;
        }
    }

    public void Push(double? v)
    {
        if (v is { } x) { Value = x; HasValue = true; if (x > Max) Max = x; }
        else HasValue = false;
        OnPropertyChanged(nameof(Text)); OnPropertyChanged(nameof(ShortText)); OnPropertyChanged(nameof(MaxText));
        OnPropertyChanged(nameof(Tip)); OnPropertyChanged(nameof(Brush));
    }
}

/// <summary>Una placa de video en el monitor: zonas de temperatura, uso por motor y datos generales.</summary>
public sealed class GpuCardItem : ObservableObject
{
    // Orden en que se muestran las zonas, con su nombre, nombre corto, explicación y límites (aviso, crítico).
    private static readonly (string Key, string Name, string Short, string About, double Warn, double Crit)[] ZoneInfo =
    {
        ("core", "Chip gráfico", "Chip", "Temperatura general del chip gráfico.", 75, 88),
        ("hotspot", "Punto caliente", "Pico", "La zona más caliente del chip. Suele estar entre 10 y 20 °C por encima de la temperatura del chip.", 90, 102),
        ("memory", "Memoria de video", "VRAM", "El chip de memoria de video más caliente.", 90, 100),
        ("vrcore", "Reguladores del chip", "VRM", "Reguladores de voltaje (VRM) que alimentan el chip gráfico.", 90, 105),
        ("vrmem", "Reguladores de la memoria", "VRM mem.", "Reguladores de voltaje de la memoria de video.", 90, 105),
        ("vrsoc", "Reguladores del SoC", "VRM SoC", "Reguladores de voltaje de los controladores internos del chip (SoC).", 90, 105),
        ("psu", "Etapa de alimentación", "Alim.", "Etapa de alimentación de la placa.", 90, 105),
        ("board", "Placa", "Placa", "Sensor de la placa de circuito.", 75, 90),
        ("liquid", "Líquido refrigerante", "Líquido", "Temperatura del líquido del circuito de refrigeración.", 45, 55),
        ("plx", "Puente PCIe (PLX)", "PLX", "Chip puente PCI Express de las placas con dos GPU.", 85, 100),
        ("inlet", "Entrada de aire", "Entrada", "Aire que entra al disipador.", 45, 55),
        ("outlet", "Salida de aire", "Salida", "Aire que sale del disipador.", 65, 80),
    };

    private static readonly string[] EngineOrder =
    {
        "Uso total", "3D", "Render y cálculo", "Cálculo", "Copia", "Decodificación de video", "Codificación de video",
        "Procesamiento de video", "Motor de video", "Multimedia", "Controlador de memoria", "Bus PCIe",
    };

    public GpuCardItem(GpuReading r)
    {
        Id = r.Id; Name = r.Name; Vendor = r.Vendor; IsIntegrated = r.Integrated;
    }

    public string Id { get; }
    public string Name { get; }
    public string Vendor { get; }
    public bool IsIntegrated { get; }
    public bool IsDedicated => !IsIntegrated;
    public string KindText => IsIntegrated ? L.F("{0} · integrada al procesador", Vendor) : L.F("{0} · placa de video dedicada", Vendor);

    /// <summary>Zonas con lectura, en orden (en las integradas, sólo la temperatura general).</summary>
    public ObservableCollection<GpuZoneItem> Zones { get; } = new();
    /// <summary>Uso de cada motor de la GPU.</summary>
    public ObservableCollection<GpuZoneItem> Engines { get; } = new();

    private double _general;
    private bool _hasGeneral, _hasZones, _hasEngines, _hasWarning;
    private string _summary = "", _info = "", _note = "", _warning = "", _generalText = "n/d";
    private int _version;
    public double General { get => _general; private set => Set(ref _general, value); }
    public bool HasGeneral { get => _hasGeneral; private set => Set(ref _hasGeneral, value); }
    public string GeneralText { get => _generalText; private set => Set(ref _generalText, value); }
    public bool HasZones { get => _hasZones; private set => Set(ref _hasZones, value); }
    public bool HasEngines { get => _hasEngines; private set => Set(ref _hasEngines, value); }
    public string Summary { get => _summary; private set => Set(ref _summary, value); }
    public string InfoLine { get => _info; private set => Set(ref _info, value); }
    /// <summary>Qué informa esta marca o este modelo (y qué no).</summary>
    public string Note { get => _note; private set => Set(ref _note, value); }
    public string Warning { get => _warning; private set => Set(ref _warning, value); }
    public bool HasWarning { get => _hasWarning; private set => Set(ref _hasWarning, value); }
    /// <summary>Cambia en cada lectura: redibuja el mapa de la placa.</summary>
    public int Version { get => _version; private set => Set(ref _version, value); }

    public void Push(GpuReading r)
    {
        // --- zonas de temperatura
        var wanted = IsIntegrated
            ? (r.General is not null ? new[] { "general" } : Array.Empty<string>())
            : ZoneInfo.Where(z => r.Temps.ContainsKey(z.Key)).Select(z => z.Key).ToArray();
        if (!Zones.Select(z => z.Key).SequenceEqual(wanted))
        {
            Zones.Clear();
            foreach (var k in wanted)
            {
                if (k == "general")
                {
                    Zones.Add(new GpuZoneItem("general", "Temperatura general", "GPU",
                        r.CpuSharedTemp is not null ? "No tiene sensor propio: es la temperatura del procesador, con el que comparte el chip." : "Temperatura general de los gráficos integrados.",
                        true, 80, 95));
                    continue;
                }
                var info = ZoneInfo.First(z => z.Key == k);
                string name = info.Name, about = info.About;
                if (k == "core" && Vendor == "AMD") { name = "Chip gráfico (borde)"; about = "AMD la llama «Edge»: la temperatura del borde del chip."; }
                if (k == "hotspot" && Vendor == "AMD") about = "AMD lo llama «Junction»: la zona más caliente del chip. Suele estar entre 10 y 20 °C por encima del borde.";
                Zones.Add(new GpuZoneItem(k, name, info.Short, about, true, info.Warn, info.Crit));
            }
        }
        foreach (var z in Zones) z.Push(z.Key == "general" ? r.General : r.Temps.TryGetValue(z.Key, out var v) ? v : null);
        HasZones = Zones.Count > 0;

        // --- uso por motor
        var engines = r.Engines.OrderBy(e => Array.IndexOf(EngineOrder, e.Name) is var i && i < 0 ? 99 : i).ToList();
        if (!Engines.Select(e => e.Key).SequenceEqual(engines.Select(e => e.Name)))
        {
            Engines.Clear();
            foreach (var e in engines) Engines.Add(new GpuZoneItem(e.Name, e.Name, e.Name, "", false, 85, 97));
        }
        for (int i = 0; i < engines.Count; i++) Engines[i].Push(engines[i].Value);
        HasEngines = Engines.Count > 0;

        // --- temperatura general
        if (r.General is { } g) { General = g; HasGeneral = true; GeneralText = $"{g:0} °C"; }
        else { General = 0; HasGeneral = false; GeneralText = "n/d"; }

        // --- resumen
        if (!IsIntegrated && Zones.Count >= 2)
        {
            var hot = Zones.MaxBy(z => z.Value)!;
            string s = L.F("Más caliente: {0} ({1:0} °C)", L.T(hot.Name), hot.Value);
            if (r.Temps.TryGetValue("core", out var c) && r.Temps.TryGetValue("hotspot", out var h))
                s += " · " + L.F("diferencia entre el chip y el punto caliente: {0:0} °C", h - c);
            Summary = s;
            // una diferencia grande con el chip en carga suele ser mal contacto del disipador
            bool bad = r.Temps.TryGetValue("core", out var c2) && r.Temps.TryGetValue("hotspot", out var h2) && c2 >= 50 && h2 - c2 >= 28;
            Warning = bad ? L.T("El punto caliente está muy por encima del chip: una diferencia de más de 25–30 °C en carga suele indicar mal contacto del disipador o pasta térmica seca.") : "";
        }
        else if (!IsIntegrated && Zones.Count == 1) { Summary = L.F("Este modelo informa una sola zona: {0}.", L.T(Zones[0].Name)); Warning = ""; }
        else { Summary = ""; Warning = ""; }
        HasWarning = Warning.Length > 0;

        // --- datos generales
        var parts = new List<string>();
        if (r.FanRpm is { } rpm) parts.Add(r.FanPercent is { } fp ? L.F("ventilador {0:0} RPM ({1:0} %)", rpm, fp) : L.F("ventilador {0:0} RPM", rpm));
        else if (r.FanPercent is { } fp2) parts.Add(L.F("ventilador {0:0} %", fp2));
        if (r.CoreClock is { } cc && cc > 0) parts.Add(L.F("reloj {0:0} MHz", cc));
        if (r.MemClock is { } mc && mc > 0) parts.Add(L.F("memoria {0:0} MHz", mc));
        if (r.Power is { } pw && pw > 0) parts.Add(r.PowerLimitPercent is { } pl ? L.F("consumo {0:0} W ({1:0} % del límite)", pw, pl) : L.F("consumo {0:0} W", pw));
        if (r.MemUsedMb is { } mu && r.MemTotalMb is { } mt && mt > 0) parts.Add(L.F("VRAM {0:0.0} / {1:0.0} GB", mu / 1024, mt / 1024));
        else if (r.MemUsedMb is { } mu2 && mu2 > 0) parts.Add(L.F("memoria usada {0:0.0} GB", mu2 / 1024));
        string line = string.Join(" · ", parts);
        InfoLine = line.Length > 0 ? char.ToUpper(line[0], L.Culture) + line[1..] : "";

        Note = NoteFor(r);
        Version++;
    }

    /// <summary>Qué puede informar cada marca y modelo.</summary>
    private string NoteFor(GpuReading r)
    {
        if (r.Integrated)
            return L.T(r.CpuSharedTemp is not null
                ? "Gráficos integrados al procesador: no tienen sensor propio y comparten el chip con la CPU, así que la temperatura general es la del procesador."
                : r.General is null
                    ? "Este equipo no informa la temperatura de los gráficos integrados. Con el driver PawnIO y SPECS OPTIMUS abierto como administrador se muestra la del procesador, con el que comparten el chip."
                    : "Gráficos integrados al procesador: comparten el chip con la CPU, así que se muestra sólo la temperatura general.");
        var notes = new List<string>();
        switch (r.Vendor)
        {
            case "NVIDIA":
                if (!r.Temps.ContainsKey("hotspot"))
                    notes.Add(r.Name.Contains("RTX 50", StringComparison.OrdinalIgnoreCase)
                        ? L.T("En la serie RTX 50, NVIDIA bloqueó la lectura del punto caliente para los programas externos: se muestran el chip y la memoria.")
                        : L.T("Este modelo no informa el punto caliente."));
                if (!r.Temps.ContainsKey("memory"))
                    notes.Add(L.T("Las placas NVIDIA informan la temperatura de la memoria sólo si usan memoria GDDR6X o GDDR7; con GDDR6 o anteriores no está disponible."));
                if (notes.Count == 0) notes.Add(L.T("NVIDIA informa el chip, el punto caliente y la memoria."));
                break;
            case "AMD":
                notes.Add(L.T("Las Radeon informan el borde del chip (Edge), el punto caliente (Junction), la memoria y, según el modelo y el driver, los reguladores de voltaje."));
                break;
            default:
                notes.Add(L.T("Las Intel Arc informan la temperatura del chip y de la memoria."));
                break;
        }
        if (r.Temps.Count == 0)
            notes.Add(L.T("El driver de esta placa no está informando temperaturas. Actualizá el driver de video y volvé a abrir SPECS OPTIMUS."));
        return string.Join(" ", notes);
    }
}
