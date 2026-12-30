namespace Specs.Models;

public sealed class ReportData
{
    public DateTime Generated { get; } = DateTime.Now;
    public string ComputerName { get; init; } = Environment.MachineName;
    public string UserName { get; init; } = Environment.UserName;
    /// <summary>Section name -> groups of key/value facts.</summary>
    public Dictionary<string, List<InfoGroup>> Sections { get; init; } = new();
    public List<StorageDevice> Storage { get; init; } = new();
    public DiskBenchmarkResult? DiskBenchmark { get; init; }
    public CpuBenchmarkResult? CpuBenchmark { get; init; }
    public RamBenchmarkResult? RamBenchmark { get; init; }
    public SystemScore? Score { get; init; }
    /// <summary>Sin datos personales: el resumen gráfico del PDF tampoco muestra los nombres de las unidades.</summary>
    public bool HidePersonal { get; init; }
}
