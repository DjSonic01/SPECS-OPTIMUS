using Specs.Models;

namespace Specs.Services;

public static class GpuService
{
    public static List<InfoGroup> Collect()
    {
        var groups = new List<InfoGroup>();
        int i = 0;
        foreach (var gpu in Wmi.Query("SELECT * FROM Win32_VideoController"))
        {
            i++;
            var g = new InfoGroup($"GPU {i} — {Wmi.Str(gpu, "Name")}", "");
            g.Add("Modelo", Wmi.Str(gpu, "Name"));
            var vram = Wmi.U64(gpu, "AdapterRAM");
            g.Add("Memoria dedicada", vram > 0 ? Format.Bytes(vram) : ReadVramFromRegistry(Wmi.Str(gpu, "PNPDeviceID")));
            g.Add("Versión del controlador", Wmi.Str(gpu, "DriverVersion"));
            g.Add("Fecha del controlador", Wmi.Date(gpu, "DriverDate")?.ToString("yyyy-MM-dd"));
            var w = Wmi.I32(gpu, "CurrentHorizontalResolution");
            var h = Wmi.I32(gpu, "CurrentVerticalResolution");
            g.AddIf(w > 0, "Resolución actual", $"{w} × {h}");
            var hz = Wmi.I32(gpu, "CurrentRefreshRate");
            g.AddIf(hz > 0, "Frecuencia de actualización", $"{hz} Hz");
            g.Add("Procesador de video", Wmi.Str(gpu, "VideoProcessor"));
            g.Add("Estado", Wmi.Str(gpu, "Status"));
            groups.Add(g);
        }

        var monitors = new InfoGroup("Monitores", "");
        int mi = 0;
        foreach (var mon in Wmi.Query("SELECT * FROM WmiMonitorID", @"root\wmi"))
        {
            mi++;
            string name = DecodeWmiString(mon, "UserFriendlyName");
            string serial = DecodeWmiString(mon, "SerialNumberID");
            monitors.Add(L.F("Monitor {0}", mi), string.IsNullOrWhiteSpace(name) ? "Monitor genérico" : $"{name} (N/S {serial})");
        }
        if (mi == 0) monitors.Add("Monitores", $"{GetSystemMetrics(80)}"); // SM_CMONITORS
        groups.Add(monitors);
        return groups;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    private static string ReadVramFromRegistry(string pnpId)
    {
        // AdapterRAM caps at 4GB (uint32); qwMemorySize in the driver key is accurate.
        try
        {
            using var root = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (root is null) return "Desconocido";
            foreach (var sub in root.GetSubKeyNames().Where(n => n.Length == 4))
            {
                using var k = root.OpenSubKey(sub);
                if (k?.GetValue("HardwareInformation.qwMemorySize") is long qw && qw > 0)
                    return Format.Bytes((ulong)qw);
            }
        }
        catch (Exception ex) { Log.Once("GPU memory size", ex); }
        return "Desconocido";
    }

    private static string DecodeWmiString(System.Management.ManagementBaseObject o, string prop)
    {
        try
        {
            if (o[prop] is ushort[] chars)
                return new string(chars.TakeWhile(c => c != 0).Select(c => (char)c).ToArray()).Trim();
        }
        catch (Exception ex) { Log.Once("GPU monitor name", ex); }
        return "";
    }
}
