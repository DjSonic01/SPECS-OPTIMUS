using System.Text;

namespace Specs.Core;

/// <summary>
/// Una muestra del diagnóstico de red (una por segundo). Cada tramo vale los milisegundos de respuesta,
/// <see cref="NetDiagRules.Lost"/> si no hubo respuesta o <see cref="NetDiagRules.Skipped"/> si no se midió.
/// </summary>
public readonly record struct NetSample(DateTime Time, double Router, double Internet, double Dns);

public enum NetChannel { Router, Internet, Dns }
public enum NetLevel { Info, Good, Warning, Bad }

public sealed record ChannelStats(int Sent, int Lost, double LossPercent, double Average, double Max, double Jitter);
public sealed record NetCut(NetChannel Channel, DateTime Start, TimeSpan Duration, bool Ongoing);
public sealed record NetResult(ChannelStats Router, ChannelStats Internet, ChannelStats Dns, IReadOnlyList<NetCut> Cuts,
                               NetLevel Level, Txt Verdict, IReadOnlyList<Txt> Notes);

/// <summary>Cuentas y conclusiones del diagnóstico de red.</summary>
public static class NetDiagRules
{
    public const double Lost = -1;
    public const double Skipped = double.NaN;
    /// <summary>Con menos respuestas pedidas que esto no se saca ninguna conclusión.</summary>
    public const int MinSamples = 10;
    /// <summary>Fallas seguidas que se consideran un corte.</summary>
    public const int CutLength = 3;
    /// <summary>Variación (ms) a partir de la cual la conexión se considera inestable.</summary>
    public const double HighJitter = 30;

    public static double Value(NetSample s, NetChannel c) => c switch { NetChannel.Router => s.Router, NetChannel.Internet => s.Internet, _ => s.Dns };

    /// <summary>Cada cuántos segundos se mide ese tramo.</summary>
    public static int Interval(NetChannel c) => c == NetChannel.Dns ? 5 : 1;

    public static ChannelStats Stats(IReadOnlyList<NetSample> samples, NetChannel c)
    {
        int sent = 0, lost = 0, ok = 0, steps = 0;
        double sum = 0, max = 0, previous = double.NaN, variation = 0;
        foreach (var s in samples)
        {
            double v = Value(s, c);
            if (double.IsNaN(v)) continue;
            sent++;
            if (v < 0) { lost++; continue; }
            ok++; sum += v; max = Math.Max(max, v);
            if (!double.IsNaN(previous)) { variation += Math.Abs(v - previous); steps++; }
            previous = v;
        }
        return new(sent, lost, sent == 0 ? 0 : 100.0 * lost / sent, ok == 0 ? 0 : sum / ok, max, steps == 0 ? 0 : variation / steps);
    }

    public static List<NetCut> Cuts(IReadOnlyList<NetSample> samples, NetChannel c)
    {
        var cuts = new List<NetCut>();
        int run = 0;
        DateTime start = default, last = default;
        foreach (var s in samples)
        {
            double v = Value(s, c);
            if (double.IsNaN(v)) continue;
            if (v < 0)
            {
                if (run++ == 0) start = s.Time;
                last = s.Time;
                continue;
            }
            if (run >= CutLength) cuts.Add(new(c, start, s.Time - start, false));
            run = 0;
        }
        if (run >= CutLength) cuts.Add(new(c, start, last - start + TimeSpan.FromSeconds(Interval(c)), true));
        return cuts;
    }

    public static NetResult Analyze(IReadOnlyList<NetSample> samples, bool wifi)
    {
        var router = Stats(samples, NetChannel.Router);
        var internet = Stats(samples, NetChannel.Internet);
        var dns = Stats(samples, NetChannel.Dns);
        var routerCuts = Cuts(samples, NetChannel.Router);
        var internetCuts = Cuts(samples, NetChannel.Internet);
        var dnsCuts = Cuts(samples, NetChannel.Dns);

        bool routerSilent = router.Sent > 0 && router.Lost == router.Sent;
        bool routerUsable = router.Sent > 0 && !routerSilent;
        bool routerFails = routerUsable && (routerCuts.Count > 0 || router.Lost >= CutLength && router.LossPercent >= 2);
        bool internetFails = internetCuts.Count > 0 || internet.Lost >= CutLength && internet.LossPercent >= 2;
        bool dnsFails = dnsCuts.Count > 0 || dns.Lost >= CutLength && dns.LossPercent >= 5;

        var notes = new List<Txt>();
        NetLevel level;
        Txt verdict;
        const string cable = "Estás por Wi-Fi: probá con un cable de red o acercate al router y repetí la prueba.";

        if (internet.Sent < MinSamples)
        {
            level = NetLevel.Info;
            verdict = new("Todavía no hay datos suficientes para sacar una conclusión.");
        }
        else if (internetFails)
        {
            bool allLost = internet.Lost == internet.Sent;
            level = NetLevel.Bad;
            if (allLost && dns.Sent > dns.Lost && !dnsFails)
            {
                level = NetLevel.Warning;
                verdict = new("La prueba hacia internet no recibe respuesta, pero el DNS sí contesta. Puede que tu red, una VPN o un firewall bloqueen este tipo de prueba.");
            }
            else if (allLost && !routerUsable && dns.Lost == dns.Sent)
                verdict = new("No hubo respuesta de ningún lado. Revisá que la PC esté conectada a la red (cable o Wi-Fi) y que el router esté encendido.");
            else if (routerFails && FailedTogether(samples) >= 0.5)
            {
                verdict = new("El problema parece estar entre tu PC y el router.");
                notes.Add(wifi ? new(cable) : new("Revisá el cable de red y reiniciá el router."));
            }
            else if (routerUsable)
            {
                verdict = new("El router contesta, pero internet falla: apunta al proveedor o a la línea.");
                notes.Add(new("Reiniciá el módem. Si sigue, reclamá a tu proveedor con el informe guardado."));
            }
            else
            {
                verdict = new("La conexión a internet falla, pero sin respuesta del router no se puede saber en qué tramo.");
                if (wifi) notes.Add(new(cable));
            }
        }
        else if (dnsFails)
        {
            level = NetLevel.Warning;
            verdict = new("La conexión responde, pero falla el servidor DNS (el que convierte los nombres de las páginas en direcciones).");
            notes.Add(new("Reiniciá el router. Si sigue, consultá a tu proveedor o probá otro servidor DNS."));
        }
        else if (internet.Jitter >= HighJitter || routerUsable && router.Jitter >= HighJitter)
        {
            level = NetLevel.Warning;
            verdict = new("Conexión inestable: el tiempo de respuesta varía mucho.");
            notes.Add(new("Pausá descargas, videos y copias en la nube y repetí la prueba."));
            if (wifi) notes.Add(new(cable));
        }
        else
        {
            level = NetLevel.Good;
            verdict = new("No se detectaron fallas.");
        }

        if (router.Sent == 0 && internet.Sent >= MinSamples)
            notes.Add(new("No se encontró la puerta de enlace, así que el tramo hasta el router no se mide."));
        else if (routerSilent && !internetFails && internet.Sent >= MinSamples)
            notes.Add(new("Tu router no contesta esta prueba, es normal."));

        var cuts = routerSilent ? new List<NetCut>() : routerCuts;
        cuts = cuts.Concat(internetCuts).Concat(dnsCuts).OrderBy(c => c.Start).ToList();
        return new(router, internet, dns, cuts, level, verdict, notes);
    }

    /// <summary>De las fallas hacia internet, qué parte coincidió con una falla del router.</summary>
    private static double FailedTogether(IReadOnlyList<NetSample> samples)
    {
        int lost = 0, both = 0;
        foreach (var s in samples)
        {
            if (!(s.Internet < 0)) continue;
            lost++;
            if (s.Router < 0) both++;
        }
        return lost == 0 ? 0 : (double)both / lost;
    }

    public static string ChannelName(NetChannel c) => c switch { NetChannel.Router => "Router", NetChannel.Internet => "Internet", _ => "DNS" };

    /// <summary>
    /// Informe de texto para guardar. Solo lleva fechas, cortes y números: ninguna dirección ni nombre de equipo o de red.
    /// </summary>
    public static string Report(IReadOnlyList<NetSample> samples, bool wifi, Func<Txt, string> t)
    {
        var r = Analyze(samples, wifi);
        var sb = new StringBuilder();
        sb.AppendLine("SPECS OPTIMUS — " + t(new("Diagnóstico de red")));
        if (samples.Count > 0)
            sb.AppendLine(t(new("Desde {0} hasta {1}", samples[0].Time.ToString("dd/MM/yyyy HH:mm:ss"), samples[^1].Time.ToString("dd/MM/yyyy HH:mm:ss"))));
        sb.AppendLine(t(new(wifi ? "Conexión: Wi-Fi" : "Conexión: cable u otra")));
        sb.AppendLine();
        sb.AppendLine(t(new("Conclusión")) + ": " + t(r.Verdict));
        foreach (var n in r.Notes) sb.AppendLine("  " + t(n));
        sb.AppendLine();
        foreach (var (c, s) in new[] { (NetChannel.Router, r.Router), (NetChannel.Internet, r.Internet), (NetChannel.Dns, r.Dns) })
        {
            sb.AppendLine(t(new(ChannelName(c))));
            if (s.Sent == 0) { sb.AppendLine("  " + t(new("Sin medir"))); continue; }
            sb.AppendLine("  " + t(new("Pruebas: {0} · sin respuesta: {1} ({2})", s.Sent, s.Lost, s.LossPercent.ToString("0.#") + " %")));
            sb.AppendLine("  " + t(new("Promedio: {0} · máximo: {1} · variación: {2}", s.Average.ToString("0") + " ms", s.Max.ToString("0") + " ms", s.Jitter.ToString("0") + " ms")));
        }
        sb.AppendLine();
        sb.AppendLine(t(new("Cortes")));
        if (r.Cuts.Count == 0) sb.AppendLine("  " + t(new("Sin cortes.")));
        foreach (var c in r.Cuts)
            sb.AppendLine($"  {c.Start:dd/MM/yyyy HH:mm:ss} · {t(new(ChannelName(c.Channel)))} · {c.Duration.TotalSeconds:0} s");
        return sb.ToString();
    }

    // ------------------------------------------------------------ DNS (consulta directa, sin caché)

    /// <summary>Consulta DNS de un registro A.</summary>
    public static byte[] DnsQuery(ushort id, string name)
    {
        var p = new List<byte> { (byte)(id >> 8), (byte)id, 0x01, 0x00, 0, 1, 0, 0, 0, 0, 0, 0 };
        foreach (var label in name.Split('.', StringSplitOptions.RemoveEmptyEntries))
        {
            p.Add((byte)label.Length);
            p.AddRange(Encoding.ASCII.GetBytes(label));
        }
        p.AddRange(new byte[] { 0, 0, 1, 0, 1 });
        return p.ToArray();
    }

    /// <summary>La respuesta es de esa consulta, sin error y con al menos un resultado.</summary>
    public static bool DnsAnswered(byte[] reply, int length, ushort id)
        => length >= 12 && reply.Length >= length && reply[0] == (byte)(id >> 8) && reply[1] == (byte)id
           && (reply[2] & 0x80) != 0 && (reply[3] & 0x0F) == 0 && (reply[6] << 8 | reply[7]) > 0;
}
