using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using Specs.Core;

namespace Specs.Services;

/// <summary>Adónde se apunta la prueba en esta conexión.</summary>
public sealed record NetTarget(IPAddress? Gateway, IPAddress? DnsServer, bool Wifi);

/// <summary>
/// Diagnóstico de red: cada segundo, un ping al router y otro a 1.1.1.1 (Cloudflare); cada cinco, una consulta
/// directa al servidor DNS del sistema (así no contesta la caché de Windows).
/// </summary>
public static class NetDiagService
{
    private static readonly IPAddress Cloudflare = IPAddress.Parse("1.1.1.1");
    private const string DnsName = "one.one.one.one";
    private static readonly TimeSpan PingTimeout = TimeSpan.FromMilliseconds(900);

    public static async Task RunAsync(TimeSpan duration, IProgress<NetSample> samples, IProgress<NetTarget> target, CancellationToken ct)
    {
#if PRUEBAS
        if (DiagSample.Active) { await DiagSample.RunAsync(duration, samples, target, ct); return; }
#endif
        var clock = Stopwatch.StartNew();
        var where = FindTarget();
        target.Report(where);
        var next = TimeSpan.Zero;
        for (int tick = 0; clock.Elapsed < duration; tick++)
        {
            ct.ThrowIfCancellationRequested();
            var time = DateTime.Now;
            var router = Ping(where.Gateway, ct);
            var internet = Ping(Cloudflare, ct);
            var dns = tick % NetDiagRules.Interval(NetChannel.Dns) == 0 ? Resolve(where.DnsServer, ct) : Task.FromResult(NetDiagRules.Skipped);
            var sample = new NetSample(time, await router, await internet, await dns);
            ct.ThrowIfCancellationRequested();
            samples.Report(sample);

            // si la red cambió (otro Wi-Fi, cable), se apunta al router nuevo; sin red se conserva el último
            if (tick % 5 == 4)
            {
                var now = FindTarget();
                var updated = now.Gateway is null ? where : now;
                if (updated != where) target.Report(where = updated);
            }

            next += TimeSpan.FromSeconds(1);
            var wait = next - clock.Elapsed;
            if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);
            else if (wait < TimeSpan.FromSeconds(-5)) next = clock.Elapsed;   // la PC estuvo suspendida: no recuperar de golpe
        }
    }

    private static async Task<double> Ping(IPAddress? address, CancellationToken ct)
    {
        if (address is null) return NetDiagRules.Skipped;
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(address, PingTimeout, cancellationToken: ct);
            return reply.Status == IPStatus.Success ? reply.RoundtripTime : NetDiagRules.Lost;
        }
        catch (PlatformNotSupportedException) { return NetDiagRules.Skipped; }
        catch (Exception) when (!ct.IsCancellationRequested) { return NetDiagRules.Lost; }
    }

    private static async Task<double> Resolve(IPAddress? server, CancellationToken ct)
    {
        if (server is null) return NetDiagRules.Skipped;
        try
        {
            using var socket = new Socket(server.AddressFamily, SocketType.Dgram, ProtocolType.Udp);
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(2000);
            ushort id = (ushort)RandomNumberGenerator.GetInt32(1, ushort.MaxValue);
            var clock = Stopwatch.StartNew();
            await socket.ConnectAsync(new IPEndPoint(server, 53), limit.Token);
            await socket.SendAsync(NetDiagRules.DnsQuery(id, DnsName), SocketFlags.None, limit.Token);
            var buffer = new byte[1500];
            int length = await socket.ReceiveAsync(buffer, SocketFlags.None, limit.Token);
            return NetDiagRules.DnsAnswered(buffer, length, id) ? clock.Elapsed.TotalMilliseconds : NetDiagRules.Lost;
        }
        catch (Exception) when (!ct.IsCancellationRequested) { return NetDiagRules.Lost; }
    }

    private static NetTarget FindTarget()
    {
        try
        {
            var nics = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .Select(n => (Nic: n, Props: n.GetIPProperties())).ToList();
            var local = OutgoingAddress();
            var chosen = nics.Where(n => Gateway(n.Props) is not null)
                             .OrderByDescending(n => n.Props.UnicastAddresses.Any(a => a.Address.Equals(local))).FirstOrDefault();
            // una VPN puede no tener puerta de enlace: el DNS es el de la conexión por la que sale el tráfico
            var active = nics.FirstOrDefault(n => n.Props.UnicastAddresses.Any(a => a.Address.Equals(local)));
            var dnsProps = active.Props is { DnsAddresses.Count: > 0 } ? active.Props : chosen.Props;
            var dns = dnsProps?.DnsAddresses.OrderBy(a => a.AddressFamily == AddressFamily.InterNetwork ? 0 : 1)
                                            .FirstOrDefault(a => !a.IsIPv6SiteLocal);
            return new(chosen.Props is null ? null : Gateway(chosen.Props), dns,
                       chosen.Nic?.NetworkInterfaceType == NetworkInterfaceType.Wireless80211);
        }
        catch (Exception ex) { Log.Warn($"Network diagnosis: {ex.Message}"); return new(null, null, false); }
    }

    private static IPAddress? Gateway(IPInterfaceProperties props)
        => props.GatewayAddresses.Select(g => g.Address)
                .Where(a => !a.Equals(IPAddress.Any) && !a.Equals(IPAddress.IPv6Any))
                .OrderBy(a => a.AddressFamily == AddressFamily.InterNetwork ? 0 : 1).FirstOrDefault();

    /// <summary>Dirección propia con la que se sale a internet (conectar un socket UDP no envía nada).</summary>
    private static IPAddress? OutgoingAddress()
    {
        try
        {
            using var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            s.Connect(Cloudflare, 53);
            return (s.LocalEndPoint as IPEndPoint)?.Address;
        }
        catch { return null; }
    }
}
