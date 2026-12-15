using System.Diagnostics;
using Specs.Models;

namespace Specs.Services;

/// <summary>RAM bandwidth (block copy / read / write over a 256 MB buffer) and pointer-chase latency.</summary>
public static class RamBenchmarkService
{
    private const int BufferBytes = 256 * 1024 * 1024;

    public static async Task<RamBenchmarkResult> RunAsync(IProgress<string>? progress = null, CancellationToken ct = default)
        => await Task.Run(() => Run(progress, ct), ct);

    private static RamBenchmarkResult Run(IProgress<string>? progress, CancellationToken ct)
    {
        var result = new RamBenchmarkResult();

        progress?.Report("Reservando búferes…");
        var src = new byte[BufferBytes];
        var dst = new byte[BufferBytes];
        new Random(3).NextBytes(src);

        // Copy bandwidth
        progress?.Report("Ancho de banda de copia…");
        var sw = Stopwatch.StartNew();
        int passes = 0;
        while (sw.Elapsed.TotalSeconds < 1.5)
        {
            ct.ThrowIfCancellationRequested();
            Buffer.BlockCopy(src, 0, dst, 0, BufferBytes);
            passes++;
        }
        result.CopyBandwidthGBps = (double)BufferBytes * passes * 2 / sw.Elapsed.TotalSeconds / 1e9; // read+write

        // Read bandwidth (sum longs)
        progress?.Report("Ancho de banda de lectura…");
        var longs = new long[BufferBytes / 8];
        sw.Restart();
        passes = 0;
        long sink = 0;
        while (sw.Elapsed.TotalSeconds < 1.0)
        {
            ct.ThrowIfCancellationRequested();
            var span = longs.AsSpan();
            long acc = 0;
            for (int i = 0; i < span.Length; i += 8) acc += span[i];
            sink += acc;
            passes++;
        }
        result.ReadBandwidthGBps = (double)BufferBytes * passes / sw.Elapsed.TotalSeconds / 1e9;
        if (sink == long.MaxValue) progress?.Report(""); // keep sink alive

        // Write bandwidth
        progress?.Report("Ancho de banda de escritura…");
        sw.Restart();
        passes = 0;
        while (sw.Elapsed.TotalSeconds < 1.0)
        {
            ct.ThrowIfCancellationRequested();
            Array.Fill(longs, passes);
            passes++;
        }
        result.WriteBandwidthGBps = (double)BufferBytes * passes / sw.Elapsed.TotalSeconds / 1e9;

        // Latency: dependent pointer chase through a shuffled index chain (defeats prefetch)
        progress?.Report("Latencia (pointer chase)…");
        const int chainLen = 8 * 1024 * 1024; // 32 MB of int indices — larger than L3 on most CPUs
        var chain = new int[chainLen];
        var order = Enumerable.Range(0, chainLen).ToArray();
        var rnd = new Random(11);
        for (int i = chainLen - 1; i > 0; i--)
        {
            int j = rnd.Next(i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }
        for (int i = 0; i < chainLen - 1; i++) chain[order[i]] = order[i + 1];
        chain[order[chainLen - 1]] = order[0];

        int p = order[0];
        const int hops = 4_000_000;
        sw.Restart();
        for (int i = 0; i < hops; i++) p = chain[p];
        sw.Stop();
        result.LatencyNs = sw.Elapsed.TotalNanoseconds / hops;
        if (p == -1) progress?.Report(""); // keep alive

        // Current usage / pressure
        var os = Wmi.First("SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem");
        if (os is not null)
        {
            ulong total = Wmi.U64(os, "TotalVisibleMemorySize");
            ulong free = Wmi.U64(os, "FreePhysicalMemory");
            result.UsedPercent = total > 0 ? 100.0 * (total - free) / total : 0;
            result.Pressure = result.UsedPercent switch
            {
                > 90 => "Crítica — el sistema se queda sin memoria",
                > 75 => "Alta — cerrá aplicaciones o agregá RAM",
                > 50 => "Moderada",
                _ => "Baja"
            };
        }

        progress?.Report("Listo.");
        return result;
    }
}
