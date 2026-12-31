using System.Diagnostics;
using System.Management;
using Specs.Core;
using Specs.Models;

namespace Specs.Services;

/// <summary>Controlador instalado de un dispositivo.</summary>
public sealed class DriverInfo : ObservableObject
{
    /// <summary>Identificadores de hardware del dispositivo (para encontrar su actualización en Windows Update).</summary>
    public string[] HardwareIds { get; init; } = Array.Empty<string>();

    private DriverUpdate? _update;
    private string _updateStatus = "";
    private bool _installing;
    /// <summary>Actualización disponible en Windows Update para este dispositivo (null si no hay).</summary>
    public DriverUpdate? Update
    {
        get => _update;
        set { if (Set(ref _update, value)) { OnPropertyChanged(nameof(HasUpdate)); OnPropertyChanged(nameof(UpdateText)); } }
    }
    public bool HasUpdate => _update is not null;
    public string UpdateText => _update is { } u ? L.F("Actualización disponible en Windows Update · {0}", u.DateText) : "";
    /// <summary>Estado de la instalación automática de este controlador.</summary>
    public string UpdateStatus { get => _updateStatus; set => Set(ref _updateStatus, value); }
    public bool IsInstalling { get => _installing; set => Set(ref _installing, value); }

    public string Category { get; init; } = "";
    public string Device { get; init; } = "";
    public string Manufacturer { get; init; } = "";
    public string Provider { get; init; } = "";
    public string Version { get; init; } = "";
    public DateTime? Date { get; init; }
    public string DateText => Date is { } d ? d.ToString("dd/MM/yyyy") : "—";
    public string AgeText
    {
        get
        {
            if (Date is not { } d) return "";
            var days = (DateTime.Now - d).TotalDays;
            return days < 60 ? "reciente" : days < 365 ? L.F("hace {0:0} meses", days / 30) : L.F("hace {0:0.#} años", days / 365);
        }
    }
    public Severity Severity => Date is not { } d ? Severity.None : (DateTime.Now - d).TotalDays > 3 * 365 ? Severity.Warning : Severity.Good;
    public bool IsGeneric => Provider.Contains("Microsoft", StringComparison.OrdinalIgnoreCase);
    public string Note => IsGeneric ? "Controlador genérico de Windows: el del fabricante suele rendir mejor." : "";
    public string DownloadUrl => DriverService.VendorUrl(Manufacturer, Provider, Device);
}

/// <summary>Controladores de video, chipset, red, audio, almacenamiento, USB y Bluetooth (WMI Win32_PnPSignedDriver).</summary>
public static class DriverService
{
    private static readonly (string Class, string Label)[] Classes =
    {
        ("DISPLAY", "Video"), ("SYSTEM", "Chipset y placa madre"), ("NET", "Red"), ("MEDIA", "Audio"),
        ("HDC", "Almacenamiento"), ("SCSIADAPTER", "Almacenamiento"), ("BLUETOOTH", "Bluetooth"), ("USB", "USB"),
    };

    private static readonly string[] ChipsetWords =
    {
        "chipset", "smbus", "lpc", "pci express root", "management engine", "serial io", "gpio", "psp", "gna",
        "thermal", "dynamic tuning", "platform", "host bridge", "dram", "pch", "sata",
    };

    public static List<DriverInfo> Collect()
    {
        var list = new List<DriverInfo>();
        string where = string.Join(" OR ", Classes.Select(c => $"DeviceClass='{c.Class}'").Distinct());
        try
        {
            // todos los identificadores de hardware de cada dispositivo (Win32_PnPSignedDriver trae sólo el principal)
            var ids = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using var pe = new ManagementObjectSearcher("SELECT DeviceID, HardwareID FROM Win32_PnPEntity");
                foreach (ManagementObject o in pe.Get())
                    if (o["DeviceID"] is string id && o["HardwareID"] is string[] hw) ids[id] = hw;
            }
            catch (Exception ex) { Log.Warn($"Drivers (hardware IDs): {ex.Message}"); }
            using var s = new ManagementObjectSearcher($"SELECT DeviceName, DeviceClass, DeviceID, HardWareID, DriverVersion, DriverDate, Manufacturer, DriverProviderName FROM Win32_PnPSignedDriver WHERE {where}");
            foreach (ManagementObject o in s.Get())
            {
                string cls = o["DeviceClass"] as string ?? "", name = o["DeviceName"] as string ?? "";
                string mfr = o["Manufacturer"] as string ?? "", prov = o["DriverProviderName"] as string ?? "";
                if (string.IsNullOrWhiteSpace(name)) continue;
                if (cls == "SYSTEM")
                {
                    bool chip = (mfr + prov).Contains("Intel", StringComparison.OrdinalIgnoreCase) || (mfr + prov).Contains("AMD", StringComparison.OrdinalIgnoreCase)
                                || (mfr + prov).Contains("Advanced Micro", StringComparison.OrdinalIgnoreCase);
                    if (!chip || !ChipsetWords.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase))) continue;
                }
                if (cls is "NET" && (name.Contains("WAN Miniport", StringComparison.OrdinalIgnoreCase) || name.Contains("Kernel Debug", StringComparison.OrdinalIgnoreCase)
                                     || name.Contains("Virtual", StringComparison.OrdinalIgnoreCase) || name.Contains("Teredo", StringComparison.OrdinalIgnoreCase))) continue;
                if (cls is "USB" && prov.Contains("Microsoft", StringComparison.OrdinalIgnoreCase) && !name.Contains("Controller", StringComparison.OrdinalIgnoreCase)
                    && !name.Contains("controlador", StringComparison.OrdinalIgnoreCase)) continue;
                var hwIds = new List<string>();
                if (o["HardWareID"] is string main && main.Length > 0) hwIds.Add(main);
                if (o["DeviceID"] is string devId && ids.TryGetValue(devId, out var all)) hwIds.AddRange(all);
                list.Add(new DriverInfo
                {
                    HardwareIds = hwIds.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
                    Category = Classes.First(c => c.Class == cls).Label,
                    Device = name.Trim(), Manufacturer = mfr.Trim(), Provider = prov.Trim(),
                    Version = (o["DriverVersion"] as string ?? "").Trim(),
                    Date = ParseDate(o["DriverDate"] as string),
                });
            }
        }
        catch (Exception ex) { Log.Warn($"Drivers: {ex.Message}"); }
        // sin duplicados (mismo dispositivo y versión)
        return list.GroupBy(d => (d.Category, d.Device, d.Version)).Select(g => g.First())
                   .OrderBy(d => Array.FindIndex(Classes, c => c.Label == d.Category)).ThenBy(d => d.Device).ToList();
    }

    private static DateTime? ParseDate(string? cim)
    {
        if (cim is null || cim.Length < 8) return null;
        return DateTime.TryParseExact(cim[..8], "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out var d) ? d : null;
    }

    /// <summary>Página oficial de descarga de controladores del fabricante (o una búsqueda si no se conoce).</summary>
    public static string VendorUrl(string mfr, string provider, string device)
    {
        string all = $"{mfr} {provider} {device}";
        bool Has(string s) => all.Contains(s, StringComparison.OrdinalIgnoreCase);
        if (Has("NVIDIA")) return "https://www.nvidia.com/es-la/drivers/";
        if (Has("AMD") || Has("Advanced Micro") || Has("Radeon")) return "https://www.amd.com/es/support/download/drivers.html";
        if (Has("Intel")) return "https://www.intel.la/content/www/xl/es/support/detect.html";
        if (Has("Realtek")) return "https://www.realtek.com/Download/Index";
        if (Has("Killer") || Has("Qualcomm")) return "https://www.intel.la/content/www/xl/es/support/detect.html";
        if (Has("MediaTek")) return "https://www.mediatek.com/";
        if (Has("Broadcom")) return "https://www.broadcom.com/support/download-search";
        if (Has("Marvell")) return "https://www.marvell.com/support/downloads.html";
        return "https://www.google.com/search?q=" + Uri.EscapeDataString($"driver {device} {mfr}");
    }

    /// <summary>Páginas y Configuración, sin permisos de administrador; las consolas de Windows (.msc) los necesitan.</summary>
    public static void Open(string url)
    {
        if (!url.EndsWith(".msc", StringComparison.OrdinalIgnoreCase)) { Links.Open(url); return; }
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) { Log.Warn($"Open {url}: {ex.Message}"); }
    }
}
