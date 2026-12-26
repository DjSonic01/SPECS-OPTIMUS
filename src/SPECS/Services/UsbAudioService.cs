using Specs.Models;

namespace Specs.Services;

public static class UsbService
{
    public static InfoGroup Collect()
    {
        var g = new InfoGroup("Dispositivos USB", "");
        var seen = new HashSet<string>();
        foreach (var d in Wmi.Query(
            "SELECT Name, DeviceID, Manufacturer FROM Win32_PnPEntity WHERE DeviceID LIKE 'USB%'"))
        {
            string name = Wmi.Str(d, "Name");
            string id = Wmi.Str(d, "DeviceID");
            if (string.IsNullOrWhiteSpace(name) || name.Contains("Root Hub", StringComparison.OrdinalIgnoreCase))
                continue;

            var vid = System.Text.RegularExpressions.Regex.Match(id, @"VID_([0-9A-F]{4})");
            var pid = System.Text.RegularExpressions.Regex.Match(id, @"PID_([0-9A-F]{4})");
            string detail = vid.Success && pid.Success
                ? $"VID {vid.Groups[1].Value} / PID {pid.Groups[1].Value} — {Wmi.Str(d, "Manufacturer")}"
                : Wmi.Str(d, "Manufacturer");

            if (seen.Add(name + detail))
                g.Add(name, detail);
        }
        if (g.Items.Count == 0) g.Add("USB", "No se detectaron dispositivos USB");
        return g;
    }
}

public static class AudioService
{
    public static InfoGroup Collect()
    {
        var g = new InfoGroup("Dispositivos de audio", "");
        foreach (var d in Wmi.Query("SELECT * FROM Win32_SoundDevice"))
        {
            g.Add(Wmi.Str(d, "Name"),
                L.F("{0} — estado {1}", Wmi.Str(d, "Manufacturer"), Wmi.Str(d, "Status")));
        }
        if (g.Items.Count == 0) g.Add("Audio", "No se detectaron dispositivos de audio");
        return g;
    }
}
