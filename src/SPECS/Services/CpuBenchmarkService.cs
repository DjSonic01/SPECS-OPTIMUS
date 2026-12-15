using System.Diagnostics;
using System.Security.Cryptography;
using Specs.Models;

namespace Specs.Services;

/// <summary>
/// Quick CPU benchmark: SHA-256 hashing throughput (integer + SIMD path) for a fixed
/// wall-clock window. Score is normalized so ≈1000 equals a mid-range 2020 desktop core.
/// </summary>
public static class CpuBenchmarkService
{
    private const double SingleSeconds = 3.0;
    private const double MultiSeconds = 4.0;
    private const double BaselineSingleKops = 260;   // ~i5-10400 single thread, kHashes/s of 4KB blocks

    public static async Task<CpuBenchmarkResult> RunAsync(IProgress<string>? progress = null, CancellationToken ct = default)
        => await Task.Run(() => Run(progress, ct), ct);

    private static CpuBenchmarkResult Run(IProgress<string>? progress, CancellationToken ct)
    {
        var result = new CpuBenchmarkResult();

        progress?.Report("Prueba de un núcleo…");
        var (singleOps, firstHalf, secondHalf) = HashLoop(SingleSeconds, ct);
        result.SingleCoreOps = singleOps;
        result.SingleCoreScore = Math.Round(singleOps / BaselineSingleKops * 1000);

        // Throttling: if the second half of the run is >8% slower than the first, clocks dropped.
        if (firstHalf > 0)
        {
            double drop = (firstHalf - secondHalf) / firstHalf * 100;
            result.ThrottlePercent = Math.Max(0, drop);
            result.ThrottlingDetected = drop > 8;
        }

        progress?.Report("Prueba multinúcleo…");
        int threads = Environment.ProcessorCount;
        double total = 0;
        var tasks = new Task<double>[threads];
        for (int i = 0; i < threads; i++)
            tasks[i] = Task.Run(() => HashLoop(MultiSeconds, ct).ops, ct);
        Task.WaitAll(tasks, ct);
        foreach (var t in tasks) total += t.Result;

        result.MultiCoreOps = total;
        result.MultiCoreScore = Math.Round(total / BaselineSingleKops * 1000);
        result.ScalingFactor = singleOps > 0 ? total / singleOps : 0;

        progress?.Report("Listo.");
        return result;
    }

    private static (double ops, double firstHalfOps, double secondHalfOps) HashLoop(double seconds, CancellationToken ct)
    {
        var data = new byte[4096];
        new Random(7).NextBytes(data);
        using var sha = SHA256.Create();

        long count = 0, half = 0;
        var sw = Stopwatch.StartNew();
        double halfPoint = seconds / 2;
        bool halfMarked = false;
        double halfTime = 0;

        while (sw.Elapsed.TotalSeconds < seconds)
        {
            ct.ThrowIfCancellationRequested();
            for (int i = 0; i < 50; i++)
                data = sha.ComputeHash(data);
            count += 50;
            if (!halfMarked && sw.Elapsed.TotalSeconds >= halfPoint)
            {
                half = count;
                halfTime = sw.Elapsed.TotalSeconds;
                halfMarked = true;
            }
        }

        double total = sw.Elapsed.TotalSeconds;
        double kops = count / total / 1000.0;
        double firstRate = halfTime > 0 ? half / halfTime / 1000.0 : kops;
        double secondRate = (total - halfTime) > 0 ? (count - half) / (total - halfTime) / 1000.0 : kops;
        return (kops, firstRate, secondRate);
    }
}
