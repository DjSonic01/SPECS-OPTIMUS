using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Threading;
using Specs.Core;
using Specs.Services;

namespace Specs.ViewModels;

/// <summary>Muestreo periódico de programas en segundo plano, sólo mientras alguien lo mira.</summary>
public sealed class ProgramPoller
{
    private readonly ProgramUsageService _service;
    private readonly Action<ProgramSample> _show;
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Background);
    private readonly TimeSpan _interval;
    private bool _busy;
    private int _ticks;

    public ProgramPoller(ProgramUsageService service, TimeSpan interval, Action<ProgramSample> show)
    {
        _service = service;
        _interval = interval;
        _show = show;
        _timer.Tick += (_, _) => Tick();
    }

    public bool IsRunning => _timer.IsEnabled;

    public void Start()
    {
        if (_timer.IsEnabled) return;
        // la primera muestra sólo sirve de referencia: la que sigue llega enseguida
        _timer.Interval = TimeSpan.FromSeconds(1);
        _ticks = 0;
        _timer.Start();
        Tick();
    }

    public void Stop() => _timer.Stop();

    private async void Tick()
    {
        if (++_ticks == 2) _timer.Interval = _interval;
        if (_busy) return;
        _busy = true;
        try
        {
            var sample = await Task.Run(_service.Sample);
            if (sample is not null && _timer.IsEnabled) _show(sample);
        }
        catch (Exception ex) { Log.Warn($"Consumo por programa: {ex.Message}"); }
        finally { _busy = false; }
    }
}

/// <summary>Una fila de la lista; se actualiza en el lugar para no perder la selección.</summary>
public sealed class ProgramRow : ObservableObject
{
    public ProgramRow(string key) => Key = key;
    public string Key { get; }
    private string _name = "", _cpu = "", _memory = "", _disk = "", _gpu = "", _net = "";
    private int _processes;
    private double _bar;
    private bool _isWindows;
    public string Path { get; set; } = "";
    public string Name { get => _name; set => Set(ref _name, value); }
    public bool IsWindows { get => _isWindows; set => Set(ref _isWindows, value); }
    public int Processes { get => _processes; set => Set(ref _processes, value); }
    public string Cpu { get => _cpu; set => Set(ref _cpu, value); }
    public string Memory { get => _memory; set => Set(ref _memory, value); }
    public string Disk { get => _disk; set => Set(ref _disk, value); }
    public string Gpu { get => _gpu; set => Set(ref _gpu, value); }
    public string Net { get => _net; set => Set(ref _net, value); }
    /// <summary>Barra de la columna elegida, 0–100.</summary>
    public double Bar { get => _bar; set => Set(ref _bar, value); }
    public override string ToString() => Name;
}

public sealed class ProgramColumnOption : ObservableObject
{
    public ProgramColumn Column { get; init; }
    public string Name { get; init; } = "";
    public override string ToString() => L.T(Name);
}

/// <summary>Sección «Consumo por programa».</summary>
public sealed class ProgramUsageViewModel : ObservableObject
{
    private readonly ProgramPoller _poller;
    private readonly NoticeHold _hold = new();
    private ProgramNetworkService? _network;
    private long _networkAt;
    private bool _active, _hasData, _hasGpu;
    private ProgramColumnOption _column;
    private ProgramRow? _selected;
    private string _notice = "Midiendo…", _networkHint = "", _summary = "";
    private bool _isAlert;
    private List<ProgramUsage> _last = new();
    private long _totalMemory;

    public ProgramUsageViewModel()
    {
        _poller = new ProgramPoller(new ProgramUsageService(withGpu: true), TimeSpan.FromSeconds(2), Show);
        Columns.Add(new() { Column = ProgramColumn.Cpu, Name = "Procesador" });
        Columns.Add(new() { Column = ProgramColumn.Memory, Name = "Memoria" });
        Columns.Add(new() { Column = ProgramColumn.Disk, Name = "Disco" });
        Columns.Add(new() { Column = ProgramColumn.Gpu, Name = "Placa de video" });
        // la red por programa sale de eventos que Windows sólo entrega al administrador
        CanNetwork = !SafeMode.Active && ProgramNetworkService.IsElevated;
        if (CanNetwork) Columns.Add(new() { Column = ProgramColumn.Network, Name = "Red" });
        else NetworkHint = SafeMode.Active
            ? "En modo seguro no se miden la red ni la placa de video por programa."
            : "Para ver la red por programa, ejecutá SPECS OPTIMUS como administrador.";
        _column = Columns[0];
        OpenFolderCommand = new RelayCommand(OpenFolder, () => Selected is { Path.Length: > 0 });
        TaskManagerCommand = new RelayCommand(() => Open(System.IO.Path.Combine(Environment.SystemDirectory, "taskmgr.exe"), ""));
    }

    public ObservableCollection<ProgramColumnOption> Columns { get; } = new();
    public ObservableCollection<ProgramRow> Rows { get; } = new();
    public bool CanNetwork { get; }
    public RelayCommand OpenFolderCommand { get; }
    public RelayCommand TaskManagerCommand { get; }

    public ProgramColumnOption Column
    {
        get => _column;
        set
        {
            if (value is null || !Set(ref _column, value)) return;
            OnPropertyChanged(nameof(ShowNetwork));
            SyncNetwork();
            Arrange();
        }
    }

    public bool ShowNetwork => Column.Column == ProgramColumn.Network;

    public ProgramRow? Selected
    {
        get => _selected;
        set { if (Set(ref _selected, value)) System.Windows.Input.CommandManager.InvalidateRequerySuggested(); }
    }

    public string Notice { get => _notice; private set => Set(ref _notice, value); }
    public bool IsAlert { get => _isAlert; private set => Set(ref _isAlert, value); }
    public string Summary { get => _summary; private set => Set(ref _summary, value); }
    public string NetworkHint { get => _networkHint; private set => Set(ref _networkHint, value); }

    /// <summary>Se mide sólo mientras la sección está a la vista.</summary>
    public void SetActive(bool active)
    {
        if (active == _active) return;
        _active = active;
        if (active) _poller.Start();
        else { _poller.Stop(); _hold.Reset(); }
        SyncNetwork();
    }

    /// <summary>Al salir del programa: la sesión de red se cierra antes de terminar.</summary>
    public void Shutdown()
    {
        SetActive(false);
        _closing?.Wait(2000);
    }

    private Task? _closing;

    private void SyncNetwork()
    {
        bool need = _active && ShowNetwork;
        if (need && _network is null)
        {
            _network = new ProgramNetworkService();
            _network.Start(_closing);
            _networkAt = Stopwatch.GetTimestamp();
        }
        else if (!need && _network is not null)
        {
            var closing = _network;
            _network = null;
            _closing = Task.Run(closing.Dispose);
        }
    }

    private void Show(ProgramSample s)
    {
        if (_network is { } net)
        {
            double seconds = Math.Max(0.1, Stopwatch.GetElapsedTime(_networkAt).TotalSeconds);
            _networkAt = Stopwatch.GetTimestamp();
            var bytes = net.Take();
            foreach (var p in s.Programs) p.NetBytesPerSec = p.Pids.Sum(id => bytes.GetValueOrDefault(id)) / seconds;
            NetworkHint = net.Failed ? "No se pudo medir la red por programa." : "";
        }
        else if (CanNetwork) NetworkHint = "";

        _last = s.Programs;
        _totalMemory = s.TotalMemory;
        _hasGpu = s.HasGpu;
        Arrange();

        // la primera muestra todavía no tiene usos: no cuenta para el aviso
        if (!_hasData) { _hasData = true; return; }
        var notice = _hold.Push(ProgramUsageRules.Evaluate(s.Programs, s.CpuPercent, s.UsedMemory, s.TotalMemory, s.DiskBusy));
        var program = L.T(notice.Program);
        IsAlert = notice.Kind != UsageNoticeKind.None;
        Notice = notice.Kind switch
        {
            UsageNoticeKind.Memory => L.F("La memoria está casi llena y «{0}» es lo que más usa.", program),
            UsageNoticeKind.Cpu => L.F("El procesador está al límite, sobre todo por «{0}».", program),
            UsageNoticeKind.Disk => L.F("El disco está muy ocupado, sobre todo por «{0}».", program),
            _ => L.T("Nada fuera de lo normal."),
        };
        Summary = L.F("Procesador {0:0} % · memoria {1} de {2} · {3} programas",
            s.CpuPercent, Models.Format.Bytes((ulong)s.UsedMemory), Models.Format.Bytes((ulong)s.TotalMemory), s.Programs.Count);
    }

    /// <summary>Actualiza las filas y las ordena moviéndolas, sin rehacer la lista.</summary>
    private void Arrange()
    {
        var column = Column.Column;
        var sorted = ProgramUsageRules.Sort(_last, column);
        var rows = Rows.ToDictionary(r => r.Key);
        var keys = sorted.Select(p => p.Key).ToHashSet();
        for (int i = Rows.Count - 1; i >= 0; i--)
            if (!keys.Contains(Rows[i].Key)) Rows.RemoveAt(i);

        double top = column switch
        {
            ProgramColumn.Memory => _totalMemory,
            ProgramColumn.Cpu or ProgramColumn.Gpu => 100,
            _ => sorted.Count == 0 ? 0 : Math.Max(1024 * 1024, ProgramUsageRules.Value(sorted[0], column)),
        };
        for (int i = 0; i < sorted.Count; i++)
        {
            var p = sorted[i];
            if (!rows.TryGetValue(p.Key, out var row)) row = new ProgramRow(p.Key);
            row.Name = p.Name;
            row.Path = p.Path;
            row.IsWindows = p.IsWindows;
            row.Processes = p.Processes;
            row.Cpu = $"{p.Cpu:0.0} %";
            row.Memory = Models.Format.Bytes((double)p.MemoryBytes);
            row.Disk = Rate(p.IoBytesPerSec);
            row.Gpu = _hasGpu ? $"{p.Gpu:0.0} %" : "n/d";
            row.Net = Rate(p.NetBytesPerSec);
            row.Bar = top > 0 ? Math.Clamp(ProgramUsageRules.Value(p, column) / top * 100, 0, 100) : 0;

            int at = i < Rows.Count && ReferenceEquals(Rows[i], row) ? i : Rows.IndexOf(row);
            if (at < 0) Rows.Insert(i, row);
            else if (at != i) Rows.Move(at, i);
        }
    }

    private static string Rate(double bytesPerSecond) =>
        bytesPerSecond < 1024 ? "0 KB/s" : bytesPerSecond < 1024 * 1024 ? $"{bytesPerSecond / 1024:0} KB/s" : $"{bytesPerSecond / 1048576:0.0} MB/s";

    private void OpenFolder()
    {
        if (Selected is { Path.Length: > 0 } row) Open(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), $"/select,\"{row.Path}\"");
    }

    private static void Open(string file, string arguments)
    {
        try { Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = true }); }
        catch (Exception ex) { Log.Warn($"Abrir {file}: {ex.Message}"); }
    }
}
