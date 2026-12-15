using System.Collections.ObjectModel;

namespace Specs.Models;

public sealed class SmartAttribute
{
    public byte Id { get; init; }
    public string Name { get; init; } = "";
    public int Current { get; init; }
    public int Worst { get; init; }
    public int Threshold { get; init; }
    public ulong RawValue { get; init; }
    public string IdHex => $"{Id:X2}";
    public string RawDisplay => RawValue.ToString("N0");
    public Severity Severity { get; init; } = Severity.None;
}

public sealed class VolumeInfo
{
    public string DriveLetter { get; init; } = "";
    public string Label { get; init; } = "";
    public string FileSystem { get; init; } = "";
    public ulong TotalBytes { get; init; }
    public ulong FreeBytes { get; init; }
    public ulong UsedBytes => TotalBytes >= FreeBytes ? TotalBytes - FreeBytes : 0;
    public double UsedPercent => TotalBytes > 0 ? 100.0 * UsedBytes / TotalBytes : 0;
}

public sealed class StorageDevice
{
    public int Index { get; init; }
    public string PnpId { get; init; } = "";
    public string Model { get; init; } = "";
    public string Manufacturer { get; init; } = "";
    public string Serial { get; init; } = "";
    public string Firmware { get; init; } = "";
    public string Interface { get; init; } = "";          // NVMe / SATA / USB / SCSI
    public string MediaType { get; init; } = "";          // SSD / HDD / Removable
    public bool IsSsd { get; init; }
    public bool IsNvme { get; init; }
    public ulong SizeBytes { get; init; }
    public string PartitionStyle { get; init; } = "";
    public int SectorSize { get; init; }
    public string DriveLetters { get; init; } = "";
    public List<VolumeInfo> Volumes { get; init; } = new();

    // SMART / health (nullable = not reported by this device / access level)
    public double? TemperatureC { get; set; }
    public ulong? PowerOnHours { get; set; }
    public ulong? PowerCycles { get; set; }
    public double? HostReadsTb { get; set; }
    public double? HostWrittenTb { get; set; }
    public ulong? ReallocatedSectors { get; set; }
    public ulong? PendingSectors { get; set; }
    public ulong? UncorrectableErrors { get; set; }
    public ulong? UnsafeShutdowns { get; set; }
    public ulong? MediaErrors { get; set; }
    public double? AvailableSparePercent { get; set; }
    public double? PercentageUsed { get; set; }           // NVMe wear (0-100+)
    public ulong? WearLevelCount { get; set; }
    public bool? TrimEnabled { get; set; }
    public string SmartStatus { get; set; } = "Desconocido";  // OK / Pred Fail / Unknown

    public double HealthPercent { get; set; } = -1;       // -1 = unknown
    public double PerformancePercent { get; set; } = -1;
    public double RemainingLifePercent { get; set; } = -1;
    public Severity HealthSeverity { get; set; } = Severity.None;
    public string HealthLabel { get; set; } = "Desconocido";
    public List<string> HealthNotes { get; } = new();

    public ObservableCollection<SmartAttribute> SmartAttributes { get; } = new();

    public string SizeDisplay => Format.Bytes(SizeBytes);
    public string TypeDisplay => IsNvme ? "NVMe SSD" : IsSsd ? "SATA SSD" : MediaType;
}

public static class Format
{
    public static string Bytes(ulong b) => Bytes((double)b);

    public static string Bytes(double b)
    {
        string[] u = { "B", "KB", "MB", "GB", "TB", "PB" };
        int i = 0;
        while (b >= 1024 && i < u.Length - 1) { b /= 1024; i++; }
        return $"{b:0.##} {u[i]}";
    }

    public static string MbPerSec(double v) => v >= 1000 ? $"{v / 1000:0.00} GB/s" : $"{v:0.0} MB/s";
}
