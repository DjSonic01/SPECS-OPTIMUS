using System.Collections.ObjectModel;
using System.IO;
using Specs.Core;
using Specs.Models;
using Specs.Services;

namespace Specs.ViewModels;

public sealed class BenchBar : ObservableObject
{
    public string Label { get; init; } = "";
    public string ValueText { get; init; } = "";
    public double Fraction { get; init; } // 0..1 of chart width
}

public sealed class BenchmarkViewModel : ObservableObject
{
    private string _selectedDrive = "C:\\";
    private string _progress = "";
    private bool _running;
    private DiskBenchmarkResult? _disk;
    private CpuBenchmarkResult? _cpu;
    private RamBenchmarkResult? _ram;

    public BenchmarkViewModel(LiveMonitorViewModel live, Func<string, string> diskModel)
    {
        RefreshHistory();
        try
        {
            foreach (var d in DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType is DriveType.Fixed or DriveType.Removable))
                Drives.Add(d.RootDirectory.FullName);
        }
        catch (Exception ex) { Log.Warn($"Benchmark drives: {Log.Cause(ex)}"); }
        if (Drives.Count > 0) _selectedDrive = Drives[0];

        RunDiskCommand = new AsyncRelayCommand(RunDiskAsync, () => !_running);
        RunCpuCommand = new AsyncRelayCommand(RunCpuAsync, () => !_running);
        RunRamCommand = new AsyncRelayCommand(RunRamAsync, () => !_running);
        Compare = new CompareViewModel(this, live, diskModel);
    }

    /// <summary>«Antes y después».</summary>
    public CompareViewModel Compare { get; }

    public ObservableCollection<string> Drives { get; } = new();

    // ---------- historial y comparación ----------
    public ObservableCollection<BenchRow> History { get; } = new();
    public bool HasHistory => History.Count > 0;
    public RelayCommand ClearHistoryCommand => new(() =>
    {
        if (Msg.Show("¿Borrar el historial de pruebas?", "SPECS OPTIMUS", System.Windows.MessageBoxButton.YesNo) != System.Windows.MessageBoxResult.Yes) return;
        BenchmarkHistory.Clear(); RefreshHistory();
    });

    private void Record(BenchRecord r) { BenchmarkHistory.Add(r); RefreshHistory(); }

    public void RefreshHistory()
    {
        History.Clear();
        foreach (var r in BenchmarkHistory.Items.OrderByDescending(x => x.Date).Take(40)) History.Add(new BenchRow(r));
        OnPropertyChanged(nameof(HasHistory));
    }
    public ObservableCollection<BenchBar> DiskBars { get; } = new();
    public ObservableCollection<InfoItem> DiskFacts { get; } = new();
    public ObservableCollection<InfoItem> CpuFacts { get; } = new();
    public ObservableCollection<InfoItem> RamFacts { get; } = new();

    public AsyncRelayCommand RunDiskCommand { get; }
    public AsyncRelayCommand RunCpuCommand { get; }
    public AsyncRelayCommand RunRamCommand { get; }

    public DiskBenchmarkResult? DiskResult => _disk;
    public CpuBenchmarkResult? CpuResult => _cpu;
    public RamBenchmarkResult? RamResult => _ram;

    public string SelectedDrive { get => _selectedDrive; set => Set(ref _selectedDrive, value); }
    public string Progress { get => _progress; set => Set(ref _progress, value); }
    public bool IsRunning { get => _running; set { Set(ref _running, value); RaiseAll(); } }

    private void RaiseAll()
    {
        RunDiskCommand.RaiseCanExecuteChanged();
        RunCpuCommand.RaiseCanExecuteChanged();
        RunRamCommand.RaiseCanExecuteChanged();
        Compare.Refresh();
    }

    private IProgress<string> Reporter() => new Progress<string>(s => Progress = s);

    private async Task RunDiskAsync()
    {
        IsRunning = true;
        try
        {
            Progress = "Preparando la prueba de disco (archivo de 256 MB, seguro para SSD)…";
            _disk = await DiskBenchmarkService.RunAsync(SelectedDrive, Reporter());
            Record(new BenchRecord { Date = DateTime.Now, Kind = "Disco", Target = SelectedDrive, Main = Math.Round(_disk.SeqReadMBps), MainLabel = "MB/s de lectura",
                Summary = L.F("Lectura {0:0} MB/s · escritura {1:0} MB/s · 4K {2:0.0}/{3:0.0} MB/s", _disk.SeqReadMBps, _disk.SeqWriteMBps, _disk.RndReadMBps, _disk.RndWriteMBps) });
            var d = _disk;
            double max = Math.Max(Math.Max(d.SeqReadMBps, d.SeqWriteMBps), 1);
            DiskBars.Clear();
            DiskBars.Add(new BenchBar { Label = "Lectura secuencial", ValueText = Format.MbPerSec(d.SeqReadMBps), Fraction = d.SeqReadMBps / max });
            DiskBars.Add(new BenchBar { Label = "Escritura secuencial", ValueText = Format.MbPerSec(d.SeqWriteMBps), Fraction = d.SeqWriteMBps / max });
            DiskBars.Add(new BenchBar { Label = "Lectura aleatoria 4K", ValueText = Format.MbPerSec(d.RndReadMBps), Fraction = Math.Max(0.01, d.RndReadMBps / max) });
            DiskBars.Add(new BenchBar { Label = "Escritura aleatoria 4K", ValueText = Format.MbPerSec(d.RndWriteMBps), Fraction = Math.Max(0.01, d.RndWriteMBps / max) });
            DiskFacts.Clear();
            DiskFacts.Add(new InfoItem("IOPS de lectura aleatoria", d.RndReadIops.ToString("N0")));
            DiskFacts.Add(new InfoItem("IOPS de escritura aleatoria", d.RndWriteIops.ToString("N0")));
            DiskFacts.Add(new InfoItem("Latencia media de lectura", $"{d.AvgReadLatencyUs:0} µs"));
            DiskFacts.Add(new InfoItem("Latencia media de escritura", $"{d.AvgWriteLatencyUs:0} µs"));
            Progress = L.F("Prueba de almacenamiento de {0} finalizada.", d.TargetDrive);
        }
        finally { IsRunning = false; }
    }

    private async Task RunCpuAsync()
    {
        IsRunning = true;
        try
        {
            Progress = "Ejecutando prueba de CPU (≈7 s)…";
            _cpu = await CpuBenchmarkService.RunAsync(Reporter());
            Record(new BenchRecord { Date = DateTime.Now, Kind = "CPU", Main = Math.Round(_cpu.MultiCoreScore), MainLabel = "puntos multinúcleo",
                Summary = L.F("Un núcleo {0:N0} · multinúcleo {1:N0} puntos", _cpu.SingleCoreScore, _cpu.MultiCoreScore) + (_cpu.ThrottlingDetected ? L.F(" · bajó {0:0} % por temperatura", _cpu.ThrottlePercent) : "") });
            var c = _cpu;
            CpuFacts.Clear();
            CpuFacts.Add(new InfoItem("Puntaje de un núcleo", c.SingleCoreScore.ToString("N0")));
            CpuFacts.Add(new InfoItem("Puntaje multinúcleo", c.MultiCoreScore.ToString("N0")));
            CpuFacts.Add(new InfoItem("Escalado multinúcleo", $"{c.ScalingFactor:0.0}×"));
            CpuFacts.Add(new InfoItem("Throttling (limitación térmica)",
                c.ThrottlingDetected ? $"Detected ({c.ThrottlePercent:0}% drop)" : "No detectado",
                c.ThrottlingDetected ? Severity.Warning : Severity.Excellent));
            Progress = "Prueba de CPU finalizada.";
        }
        finally { IsRunning = false; }
    }

    private async Task RunRamAsync()
    {
        IsRunning = true;
        try
        {
            Progress = "Ejecutando prueba de RAM…";
            _ram = await RamBenchmarkService.RunAsync(Reporter());
            Record(new BenchRecord { Date = DateTime.Now, Kind = "RAM", Main = Math.Round(_ram.ReadBandwidthGBps, 1), MainLabel = "GB/s de lectura",
                Summary = L.F("Lectura {0:0.0} GB/s · escritura {1:0.0} GB/s · latencia {2:0} ns", _ram.ReadBandwidthGBps, _ram.WriteBandwidthGBps, _ram.LatencyNs) });
            var r = _ram;
            RamFacts.Clear();
            RamFacts.Add(new InfoItem("Ancho de banda de copia", $"{r.CopyBandwidthGBps:0.0} GB/s"));
            RamFacts.Add(new InfoItem("Ancho de banda de lectura", $"{r.ReadBandwidthGBps:0.0} GB/s"));
            RamFacts.Add(new InfoItem("Ancho de banda de escritura", $"{r.WriteBandwidthGBps:0.0} GB/s"));
            RamFacts.Add(new InfoItem("Latencia", $"{r.LatencyNs:0} ns"));
            RamFacts.Add(new InfoItem("Uso actual", $"{r.UsedPercent:0} %"));
            RamFacts.Add(new InfoItem("Presión de memoria", r.Pressure,
                r.UsedPercent > 90 ? Severity.Critical : r.UsedPercent > 75 ? Severity.Warning : Severity.Good));
            Progress = "Prueba de RAM finalizada.";
        }
        finally { IsRunning = false; }
    }
}

/// <summary>Fila del historial: resultado y diferencia con la prueba anterior y con la primera.</summary>
public sealed class BenchRow
{
    public BenchRow(BenchRecord r)
    {
        Record = r;
        var prev = BenchmarkHistory.Previous(r);
        var first = BenchmarkHistory.First(r);
        if (prev is not null && prev.Main > 0)
        {
            double d = (r.Main - prev.Main) / prev.Main * 100;
            Delta = L.F("{0:+0;-0;0} % vs. la anterior", d);
            DeltaKey = d >= 3 ? "SevExcellentBrush" : d <= -3 ? "SevCriticalBrush" : "TextDimBrush";
        }
        else { Delta = "primera prueba"; DeltaKey = "TextDimBrush"; }
        if (first is not null && first != r && prev != first && first.Main > 0)
            Delta += L.F(" · {0:+0;-0;0} % vs. la primera", (r.Main - first.Main) / first.Main * 100);
    }
    public BenchRecord Record { get; }
    public string Title => L.T(Record.Kind) + (Record.Target.Length > 0 ? $" {Record.Target.TrimEnd('\\')}" : "");
    public string Date => Record.Date.ToString("dd/MM/yyyy HH:mm");
    public string Summary => Record.Summary;
    public string Delta { get; }
    public string DeltaKey { get; }
}
