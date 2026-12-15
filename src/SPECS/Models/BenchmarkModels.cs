namespace Specs.Models;

public sealed class DiskBenchmarkResult
{
    public string TargetDrive { get; init; } = "";
    public double SeqReadMBps { get; set; }
    public double SeqWriteMBps { get; set; }
    public double RndReadMBps { get; set; }
    public double RndWriteMBps { get; set; }
    public double RndReadIops { get; set; }
    public double RndWriteIops { get; set; }
    public double AvgReadLatencyUs { get; set; }
    public double AvgWriteLatencyUs { get; set; }
    public DateTime Timestamp { get; init; } = DateTime.Now;
}

public sealed class CpuBenchmarkResult
{
    public double SingleCoreOps { get; set; }     // kOps/s
    public double MultiCoreOps { get; set; }      // kOps/s
    public double SingleCoreScore { get; set; }
    public double MultiCoreScore { get; set; }
    public double ScalingFactor { get; set; }     // multi / single
    public bool ThrottlingDetected { get; set; }
    public double ThrottlePercent { get; set; }   // performance drop across run
    public DateTime Timestamp { get; init; } = DateTime.Now;
}

public sealed class RamBenchmarkResult
{
    public double CopyBandwidthGBps { get; set; }
    public double ReadBandwidthGBps { get; set; }
    public double WriteBandwidthGBps { get; set; }
    public double LatencyNs { get; set; }
    public double UsedPercent { get; set; }
    public string Pressure { get; set; } = "";
    public DateTime Timestamp { get; init; } = DateTime.Now;
}
