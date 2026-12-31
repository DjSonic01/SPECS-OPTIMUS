using System.IO;
using System.Management;
using Specs.Core;
using Specs.Models;

namespace Specs.Services;

/// <summary>
/// Enumerates physical drives (Win32_DiskDrive + MSFT_PhysicalDisk) and maps
/// partitions to drive letters. SMART data is filled in by SmartService.
/// </summary>
public static class StorageService
{
    public static List<StorageDevice> Collect()
    {
        var devices = new List<StorageDevice>();

        // Modern storage namespace: media type (SSD/HDD), bus type, spindle speed.
        var physical = Wmi.Query("SELECT * FROM MSFT_PhysicalDisk", @"root\microsoft\windows\storage")
            .ToDictionary(p => Wmi.Str(p, "DeviceId"), p => p);

        foreach (var disk in Wmi.Query("SELECT * FROM Win32_DiskDrive"))
        {
            try
            {
                var index = Wmi.I32(disk, "Index");
                physical.TryGetValue(index.ToString(), out var pd);

                int mediaType = pd is null ? 0 : Wmi.I32(pd, "MediaType"); // 3=HDD 4=SSD 5=SCM
                int busType = pd is null ? -1 : Wmi.I32(pd, "BusType");    // 7=USB 11=SATA 17=NVMe
                string ifaceWmi = Wmi.Str(disk, "InterfaceType");
                string model = Wmi.Str(disk, "Model");

                bool isNvme = busType == 17 || model.Contains("NVMe", StringComparison.OrdinalIgnoreCase);
                bool isSsd = mediaType == 4 || isNvme ||
                             model.Contains("SSD", StringComparison.OrdinalIgnoreCase);
                bool isUsb = busType == 7 || ifaceWmi.Equals("USB", StringComparison.OrdinalIgnoreCase);

                var volumes = MapVolumes(index);

                var dev = new StorageDevice
                {
                    Index = index,
                    PnpId = Wmi.Str(disk, "PNPDeviceID"),
                    Model = model,
                    Manufacturer = GuessVendor(model),
                    Serial = Wmi.Str(disk, "SerialNumber"),
                    Firmware = Wmi.Str(disk, "FirmwareRevision"),
                    Interface = isNvme ? "NVMe (PCIe)" : isUsb ? "USB" : BusName(busType, ifaceWmi),
                    MediaType = mediaType switch
                    {
                        4 => "SSD",
                        3 => "HDD",
                        5 => "Memoria de clase almacenamiento",
                        _ => isSsd ? "SSD" : Wmi.Str(disk, "MediaType")
                    },
                    IsSsd = isSsd,
                    IsNvme = isNvme,
                    SizeBytes = Wmi.U64(disk, "Size"),
                    SectorSize = Wmi.I32(disk, "BytesPerSector"),
                    PartitionStyle = GetPartitionStyle(index),
                    DriveLetters = string.Join(", ", volumes.Select(v => v.DriveLetter)),
                    Volumes = volumes,
                };

                // TRIM (global for SSDs): DisableDeleteNotify == 0 means TRIM on
                if (isSsd) dev.TrimEnabled = GetTrimEnabled();

                // WMI SMART predict-failure status (works without admin on many systems)
                dev.SmartStatus = Wmi.Str(disk, "Status") == "OK" ? "OK" : Wmi.Str(disk, "Status");

                devices.Add(dev);
            }
            catch (Exception ex)
            {
                Log.Error("Failed to read a disk", ex);
            }
        }

        return devices.OrderBy(d => d.Index).ToList();
    }

    private static List<VolumeInfo> MapVolumes(int diskIndex)
    {
        var vols = new List<VolumeInfo>();
        try
        {
            foreach (var part in Wmi.Query(
                $"ASSOCIATORS OF {{Win32_DiskDrive.DeviceID='\\\\.\\PHYSICALDRIVE{diskIndex}'}} WHERE AssocClass=Win32_DiskDriveToDiskPartition"))
            {
                var partId = Wmi.Str(part, "DeviceID");
                foreach (var ld in Wmi.Query(
                    $"ASSOCIATORS OF {{Win32_DiskPartition.DeviceID='{partId}'}} WHERE AssocClass=Win32_LogicalDiskToPartition"))
                {
                    vols.Add(new VolumeInfo
                    {
                        DriveLetter = Wmi.Str(ld, "DeviceID"),
                        Label = Wmi.Str(ld, "VolumeName"),
                        FileSystem = Wmi.Str(ld, "FileSystem"),
                        TotalBytes = Wmi.U64(ld, "Size"),
                        FreeBytes = Wmi.U64(ld, "FreeSpace"),
                    });
                }
            }
        }
        catch (Exception ex) { Log.Warn($"Volume mapping failed for disk {diskIndex}: {ex.Message}"); }
        return vols;
    }

    private static string GetPartitionStyle(int diskIndex)
    {
        var d = Wmi.First($"SELECT PartitionStyle FROM MSFT_Disk WHERE Number={diskIndex}",
            @"root\microsoft\windows\storage");
        if (d is null) return "Desconocido";
        return Wmi.I32(d, "PartitionStyle") switch { 1 => "MBR", 2 => "GPT", _ => "RAW/Desconocido" };
    }

    private static bool? GetTrimEnabled()
    {
        try
        {
            using var p = new System.Diagnostics.Process
            {
                StartInfo = new System.Diagnostics.ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "fsutil.exe"), "behavior query DisableDeleteNotify")
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
            p.Start();
            string output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(3000);
            if (output.Contains("= 0")) return true;
            if (output.Contains("= 1")) return false;
        }
        catch (Exception ex) { Log.Once("TRIM state", ex); }
        return null;
    }

    private static string BusName(int busType, string fallback) => busType switch
    {
        1 => "SCSI",
        3 => "ATA",
        7 => "USB",
        8 => "RAID",
        9 => "iSCSI",
        10 => "SAS",
        11 => "SATA",
        12 => "SD",
        13 => "MMC",
        17 => "NVMe",
        _ => string.IsNullOrEmpty(fallback) ? "Desconocido" : fallback
    };

    private static string GuessVendor(string model)
    {
        string m = model.ToUpperInvariant();
        foreach (var (key, vendor) in VendorMap)
            if (m.Contains(key)) return vendor;
        return model.Split(' ').FirstOrDefault() ?? "Desconocido";
    }

    private static readonly (string, string)[] VendorMap =
    {
        ("SAMSUNG", "Samsung"), ("WDC", "Western Digital"), ("WD ", "Western Digital"),
        ("SEAGATE", "Seagate"), ("ST1", "Seagate"), ("ST2", "Seagate"), ("ST4", "Seagate"),
        ("KINGSTON", "Kingston"), ("CRUCIAL", "Crucial/Micron"), ("MICRON", "Micron"),
        ("INTEL", "Intel"), ("SK HYNIX", "SK hynix"), ("HYNIX", "SK hynix"),
        ("TOSHIBA", "Toshiba"), ("KIOXIA", "Kioxia"), ("SANDISK", "SanDisk"),
        ("ADATA", "ADATA"), ("CORSAIR", "Corsair"), ("PNY", "PNY"), ("LEXAR", "Lexar"),
        ("GIGABYTE", "Gigabyte"), ("MSI", "MSI"), ("PATRIOT", "Patriot"), ("TEAM", "TeamGroup"),
        ("APACER", "Apacer"), ("TRANSCEND", "Transcend"), ("HGST", "HGST/WD"), ("HITACHI", "Hitachi"),
        ("MAXTOR", "Maxtor"), ("FANXIANG", "Fanxiang"), ("NETAC", "Netac"), ("SOLIDIGM", "Solidigm"),
    };
}
