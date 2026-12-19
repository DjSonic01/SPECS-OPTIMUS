using Specs.Models;

namespace Specs.Services;

public static class MemoryService
{
    public static List<InfoGroup> Collect()
    {
        var groups = new List<InfoGroup>();
        var summary = new InfoGroup("Resumen de memoria", "");
        groups.Add(summary);

        ulong totalVisible = 0, freeKb = 0;
        var os = Wmi.First("SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem");
        if (os is not null)
        {
            totalVisible = Wmi.U64(os, "TotalVisibleMemorySize"); // KB
            freeKb = Wmi.U64(os, "FreePhysicalMemory");
        }

        var modules = Wmi.Query("SELECT * FROM Win32_PhysicalMemory");
        ulong installed = modules.Aggregate(0UL, (acc, m) => acc + Wmi.U64(m, "Capacity"));

        summary.Add("RAM instalada", installed > 0 ? Format.Bytes(installed) : Format.Bytes(totalVisible * 1024));
        summary.Add("RAM utilizable", Format.Bytes(totalVisible * 1024));
        summary.Add("RAM disponible", Format.Bytes(freeKb * 1024));
        double usedPct = totalVisible > 0 ? 100.0 * (totalVisible - freeKb) / totalVisible : 0;
        summary.Add("Uso actual", $"{usedPct:0.0} %",
            usedPct > 90 ? Severity.Critical : usedPct > 75 ? Severity.Warning : Severity.Good);
        summary.Add("Ranuras ocupadas", $"{modules.Count}");

        int slotIndex = 0;
        foreach (var m in modules)
        {
            slotIndex++;
            var g = new InfoGroup(L.F("Módulo {0} — {1}", slotIndex, Wmi.Str(m, "DeviceLocator")), "");
            g.Add("Fabricante", CleanVendor(Wmi.Str(m, "Manufacturer")));
            g.Add("Número de pieza", Wmi.Str(m, "PartNumber"));
            g.Add("Número de serie", Wmi.Str(m, "SerialNumber"));
            g.Add("Capacidad", Format.Bytes(Wmi.U64(m, "Capacity")));
            var configured = Wmi.I32(m, "ConfiguredClockSpeed");
            var rated = Wmi.I32(m, "Speed");
            g.Add("Frecuencia", configured > 0 ? $"{configured} MT/s (nominal {rated} MT/s)" : $"{rated} MT/s");
            var mv = Wmi.I32(m, "ConfiguredVoltage");
            g.AddIf(mv > 0, "Voltaje", $"{mv / 1000.0:0.##} V");
            g.Add("Tipo", MemoryType(Wmi.I32(m, "SMBIOSMemoryType"), Wmi.I32(m, "MemoryType")));
            g.Add("Formato", FormFactor(Wmi.I32(m, "FormFactor")));
            groups.Add(g);
        }

        // ECC: Win32_PhysicalMemoryArray MemoryErrorCorrection
        var arr = Wmi.First("SELECT MemoryErrorCorrection FROM Win32_PhysicalMemoryArray");
        if (arr is not null)
        {
            summary.Add("ECC", Wmi.I32(arr, "MemoryErrorCorrection") switch
            {
                3 => "Ninguna (sin ECC)",
                4 => "Paridad",
                5 => "ECC de un bit",
                6 => "ECC multibit",
                _ => "Desconocido"
            });
        }
        return groups;
    }

    private static string CleanVendor(string v)
        => string.IsNullOrWhiteSpace(v) || v.All(c => c == '0' || c == 'F' || c == ' ') ? "Desconocido" : v;

    private static string MemoryType(int smbios, int legacy) => smbios switch
    {
        26 => "DDR4",
        34 => "DDR5",
        30 => "LPDDR4",
        35 => "LPDDR5",
        24 => "DDR3",
        _ => legacy switch { 24 => "DDR3", 26 => "DDR4", _ => smbios > 0 ? L.F("Tipo SMBIOS {0}", smbios) : "Desconocido" }
    };

    private static string FormFactor(int ff) => ff switch
    {
        8 => "DIMM",
        12 => "SODIMM",
        _ => ff > 0 ? L.F("Tipo {0}", ff) : "Desconocido"
    };
}
