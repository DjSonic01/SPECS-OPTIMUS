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

    public BenchmarkViewModel()
    {
        try
        {
            foreach (var d in DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType is DriveType.Fixed or DriveType.Removable))
                Drives.Add(d.RootDirectory.FullName);
        }
        catch { }
        if (Drives.Count > 0) _selectedDrive = Drives[0];

        RunDiskCommand = new AsyncRelayCommand(RunDiskAsync, () => !_running);
        RunCpuCommand = new AsyncRelayCommand(RunCpuAsync, () => !_running);
        RunRamCommand = new AsyncRelayCommand(RunRamAsync, () => !_running);
    }

    public ObservableCollection<string> Drives { get; } = new();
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
    }

    private IProgress<string> Reporter() => new Progress<string>(s => Progress = s);

    private async Task RunDiskAsync()
    {
        IsRunning = true;
        try
        {
            Progress = "Preparando la prueba de disco (archivo de 256 MB, seguro para SSD)…";
            _disk = await DiskBenchmarkService.RunAsync(SelectedDrive, Reporter());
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
            Progress = $"Prueba de almacenamiento de {d.TargetDrive} finalizada.";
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
