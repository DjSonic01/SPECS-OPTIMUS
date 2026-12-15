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
            return $"mín {min:0.#}  ·  prom {sum / _count:0.#}  ·  máx {max:0.#} {Unit}";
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

/// <summary>Muestreo periódico de CPU, RAM, disco, GPU, red y temperaturas. Lo usan el Panel y el Monitor en vivo.</summary>
public sealed class LiveMonitorViewModel : ObservableObject, IDisposable
{
    private readonly LiveMonitorService _service = new();
    private readonly DispatcherTimer _timer;
    private readonly HashSet<object> _subscribers = new();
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

    public int[] IntervalOptions { get; } = { 1, 2, 5 };

    public int IntervalSeconds
    {
        get => AppSettings.Current.LiveIntervalSeconds;
        set
        {
            if (value < 1) value = 1;
            AppSettings.Current.LiveIntervalSeconds = value;
            AppSettings.Current.Save();
            _timer.Interval = TimeSpan.FromSeconds(value);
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
    public string SubtitleText => IsPaused ? "En pausa" : $"Actualizando cada {IntervalSeconds} s · últimos 120 registros";

    public RelayCommand TogglePauseCommand { get; }

    public LiveMonitorViewModel()
    {
        string[] keys = { "Chart1Brush", "Chart2Brush", "Chart3Brush", "Chart4Brush", "Chart5Brush" };
        int k = 0;
        foreach (var letter in _service.DriveLetters)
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

    /// <summary>Cada vista que muestra datos en vivo se suscribe; el muestreo corre mientras haya alguien mirando.</summary>
    public void Subscribe(object who) { _subscribers.Add(who); if (!_timer.IsEnabled) { _timer.Start(); Tick(); } }
    public void Unsubscribe(object who) { _subscribers.Remove(who); if (_subscribers.Count == 0) _timer.Stop(); }

    // Compatibilidad con el código anterior.
    public void Start() => Subscribe(this);
    public void Stop() => Unsubscribe(this);

    private int _busy;

    private void Tick()
    {
        if (IsPaused) return;
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        Task.Run(() =>
        {
            try
            {
                var s = _service.Sample();
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
                {
                    Cpu.Push(s.CpuPercent, $"{s.CpuPercent:0} %");
                    Ram.Push(s.RamPercent, $"{s.RamUsedGb:0.0} / {s.RamTotalGb:0.0} GB");
                    Disk.Push(s.DiskPercent, $"{s.DiskPercent:0} %");
                    foreach (var ds in DriveSeries)
                        if (s.DrivePercent.TryGetValue(ds.Letter, out var dp)) ds.Push(dp, $"{dp:0} %");
                    NetDown.Push(s.NetDownMbps, $"{s.NetDownMbps:0.0} Mbps");
                    NetUp.Push(s.NetUpMbps, $"{s.NetUpMbps:0.0} Mbps");
                    if (s.GpuPercent is { } g) { Gpu.Push(g, $"{g:0} %"); HasGpu = true; }
                    if (s.CpuTempC is { } ct) { CpuTempSeries.Push(ct, $"{ct:0} °C"); CpuTempValue = ct; }
                    if (s.GpuTempC is { } gt) { GpuTempSeries.Push(gt, $"{gt:0} °C"); GpuTempValue = gt; }
                    CpuTemp = s.CpuTempC is { } a ? $"{a:0} °C" : "n/d";
                    GpuTemp = s.GpuTempC is { } b ? $"{b:0} °C" : "n/d";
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
        _service.Dispose();
    }
}
