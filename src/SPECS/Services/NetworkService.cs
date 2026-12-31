using System.Net.NetworkInformation;
using System.Net.Sockets;
using Specs.Models;

namespace Specs.Services;

public static class NetworkService
{
    public static List<InfoGroup> Collect()
    {
        var groups = new List<InfoGroup>();

        var summary = new InfoGroup("Resumen de red", "");
        summary.Add("Conexión a Internet", IsInternetLikely() ? "Conectado (puerta de enlace accesible)" : "Sin puerta de enlace / desconectado");
        groups.Add(summary);

        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces()
                         .Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                         .OrderByDescending(n => n.OperationalStatus == OperationalStatus.Up))
            {
                var props = nic.GetIPProperties();
                var g = new InfoGroup($"{nic.Name} — {nic.Description}", "");
                g.Add("Estado", nic.OperationalStatus.ToString(),
                    nic.OperationalStatus == OperationalStatus.Up ? Severity.Good : Severity.None);
                g.Add("Tipo", nic.NetworkInterfaceType.ToString());
                g.Add("Dirección MAC", FormatMac(nic.GetPhysicalAddress().ToString()));
                if (nic.OperationalStatus == OperationalStatus.Up && nic.Speed > 0)
                    g.Add("Velocidad de enlace", $"{nic.Speed / 1_000_000.0:N0} Mbps");

                var ipv4 = props.UnicastAddresses
                    .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
                    .Select(a => a.Address.ToString());
                g.Add("IPv4", string.Join(", ", ipv4));
                var gw = props.GatewayAddresses.Select(x => x.Address.ToString()).Where(s => s != "0.0.0.0");
                g.Add("Puerta de enlace", string.Join(", ", gw));
                g.Add("DNS", string.Join(", ", props.DnsAddresses
                    .Where(a => a.AddressFamily == AddressFamily.InterNetwork).Select(a => a.ToString())));
                g.AddIf(props.DhcpServerAddresses.Count > 0, "Servidor DHCP",
                    string.Join(", ", props.DhcpServerAddresses.Select(a => a.ToString())));

                if (nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                    AddWifiSignal(g);

                groups.Add(g);
            }
        }
        catch (Exception ex)
        {
            summary.Add(L.T("Error"), ex.Message, Severity.Warning);
        }
        return groups;
    }

    private static void AddWifiSignal(InfoGroup g)
    {
        try
        {
            using var p = new System.Diagnostics.Process
            {
                StartInfo = new System.Diagnostics.ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "netsh.exe"), "wlan show interfaces")
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
            p.Start();
            var text = p.StandardOutput.ReadToEnd();
            p.WaitForExit(3000);
            var ssid = System.Text.RegularExpressions.Regex.Match(text, @"^\s*SSID\s*:\s*(.+)$", System.Text.RegularExpressions.RegexOptions.Multiline);
            var signal = System.Text.RegularExpressions.Regex.Match(text, @"(?:Signal|Se\u00f1al|Señal)\s*:\s*(\d+)\s*%");
            if (ssid.Success) g.Add("SSID Wi-Fi", ssid.Groups[1].Value.Trim());
            if (signal.Success)
            {
                int pct = int.Parse(signal.Groups[1].Value);
                g.Add("Señal Wi-Fi", $"{pct} %",
                    pct >= 70 ? Severity.Good : pct >= 40 ? Severity.Warning : Severity.Critical);
            }
        }
        catch (Exception ex) { Log.Once("Wi-Fi details", ex); }
    }

    private static bool IsInternetLikely()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces().Any(n =>
                n.OperationalStatus == OperationalStatus.Up &&
                n.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                n.GetIPProperties().GatewayAddresses.Any(g => g.Address.ToString() != "0.0.0.0"));
        }
        catch (Exception ex) { Log.Once("Network: connection check", ex); return false; }
    }

    private static string FormatMac(string raw)
        => raw.Length == 12 ? string.Join(":", Enumerable.Range(0, 6).Select(i => raw.Substring(i * 2, 2))) : raw;
}
