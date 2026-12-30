using System.Diagnostics;
using System.IO;
using Specs.Core;
using Specs.Models;

namespace Specs.Services;

/// <summary>
/// Lightweight CrystalDiskMark-style benchmark. Deliberately conservative:
/// a single 256 MB test file, ~2 s per phase, unbuffered I/O, file deleted afterwards.
/// Total writes per run ≈ 0.5 GB — negligible against SSD endurance (hundreds of TBW).
/// </summary>
public static class DiskBenchmarkService
{
    private const int FileSizeMb = 256;
    private const int SeqBlock = 1024 * 1024;      // 1 MB
    private const int RndBlock = 4096;             // 4 KB
    private const double PhaseSeconds = 2.0;
    private const FileOptions NoBuffering = (FileOptions)0x20000000; // FILE_FLAG_NO_BUFFERING

    public static async Task<DiskBenchmarkResult> RunAsync(string driveRoot, IProgress<string>? progress = null, CancellationToken ct = default)
        => await Task.Run(() => Run(driveRoot, progress, ct), ct);

    private static DiskBenchmarkResult Run(string driveRoot, IProgress<string>? progress, CancellationToken ct)
    {
        var result = new DiskBenchmarkResult { TargetDrive = driveRoot };
        string dir = Path.Combine(driveRoot, "SPECS.benchmark.tmp");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "specs-bench.bin");

        try
        {
            long fileBytes = FileSizeMb * 1024L * 1024L;
            var rnd = new Random(12345);
            var seqBuffer = new byte[SeqBlock];
            rnd.NextBytes(seqBuffer);

            // ---- Sequential write (also creates the test file) ----
            progress?.Report("Escritura secuencial…");
            long written = 0;
            var sw = Stopwatch.StartNew();
            double writeLatTotal = 0; long writeOps = 0;
            using (var fs = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.None,
                       SeqBlock, FileOptions.WriteThrough))
            {
                fs.SetLength(fileBytes);
                while (written < fileBytes)
                {
                    ct.ThrowIfCancellationRequested();
                    var t0 = sw.Elapsed.TotalMicroseconds;
                    fs.Write(seqBuffer, 0, SeqBlock);
                    writeLatTotal += sw.Elapsed.TotalMicroseconds - t0;
                    writeOps++;
                    written += SeqBlock;
                }
                fs.Flush(true);
            }
            result.SeqWriteMBps = written / 1048576.0 / sw.Elapsed.TotalSeconds;
            result.AvgWriteLatencyUs = writeOps > 0 ? writeLatTotal / writeOps : 0;

            // ---- Sequential read (unbuffered so the OS cache can't fake it) ----
            progress?.Report("Lectura secuencial…");
            long read = 0;
            sw.Restart();
            using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read,
                       SeqBlock, NoBuffering | FileOptions.SequentialScan))
            {
                var buf = new byte[SeqBlock];
                int n;
                while ((n = fs.Read(buf, 0, SeqBlock)) > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    read += n;
                    if (sw.Elapsed.TotalSeconds > PhaseSeconds * 2) break;
                }
            }
            result.SeqReadMBps = read / 1048576.0 / sw.Elapsed.TotalSeconds;

            // ---- Random 4K read ----
            progress?.Report("Lectura aleatoria 4K…");
            long rndReadBytes = 0, rndReadOps = 0;
            double readLatTotal = 0;
            sw.Restart();
            using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read,
                       RndBlock, NoBuffering | FileOptions.RandomAccess))
            {
                var buf = new byte[RndBlock];
                long blocks = fileBytes / RndBlock;
                while (sw.Elapsed.TotalSeconds < PhaseSeconds)
                {
                    ct.ThrowIfCancellationRequested();
                    long pos = (long)rnd.Next((int)blocks) * RndBlock;
                    var t0 = sw.Elapsed.TotalMicroseconds;
                    fs.Seek(pos, SeekOrigin.Begin);
                    fs.ReadExactly(buf, 0, RndBlock);
                    readLatTotal += sw.Elapsed.TotalMicroseconds - t0;
                    rndReadBytes += RndBlock;
                    rndReadOps++;
                }
            }
            result.RndReadMBps = rndReadBytes / 1048576.0 / sw.Elapsed.TotalSeconds;
            result.RndReadIops = rndReadOps / sw.Elapsed.TotalSeconds;
            result.AvgReadLatencyUs = rndReadOps > 0 ? readLatTotal / rndReadOps : 0;

            // ---- Random 4K write (write-through, small amount) ----
            progress?.Report("Escritura aleatoria 4K…");
            long rndWriteBytes = 0, rndWriteOps = 0;
            sw.Restart();
            using (var fs = new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.None,
                       RndBlock, FileOptions.WriteThrough))
            {
                var buf = new byte[RndBlock];
                rnd.NextBytes(buf);
                long blocks = fileBytes / RndBlock;
                while (sw.Elapsed.TotalSeconds < PhaseSeconds)
                {
                    ct.ThrowIfCancellationRequested();
                    long pos = (long)rnd.Next((int)blocks) * RndBlock;
                    fs.Seek(pos, SeekOrigin.Begin);
                    fs.Write(buf, 0, RndBlock);
                    rndWriteBytes += RndBlock;
                    rndWriteOps++;
                }
            }
            result.RndWriteMBps = rndWriteBytes / 1048576.0 / sw.Elapsed.TotalSeconds;
            result.RndWriteIops = rndWriteOps / sw.Elapsed.TotalSeconds;

            progress?.Report("Listo.");
        }
        catch (OperationCanceledException) { progress?.Report("Cancelado."); throw; }
        catch (Exception ex)
        {
            Log.Error("Disk benchmark failed", ex);
            progress?.Report(L.F("La prueba falló: {0}", ex.Message));
        }
        finally
        {
            try { if (File.Exists(file)) File.Delete(file); Directory.Delete(dir); }
            catch (Exception ex) { Log.Warn($"Benchmark cleanup: {ex.Message}"); }
        }
        return result;
    }
}
