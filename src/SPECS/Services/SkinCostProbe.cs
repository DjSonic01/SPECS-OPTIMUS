using System.Diagnostics;
using Specs.Core;

namespace Specs.Services;

/// <summary>Mide lo que gasta el propio programa: procesador y, si Windows deja, placa de video.</summary>
public sealed class SkinCostProbe : IDisposable
{
    private readonly ProgramUsageService _gpu = new(withDisk: false, withGpu: true);
    private readonly Stopwatch _clock = new();
    private TimeSpan _cpu;

    /// <summary>Empieza a medir. La primera lectura de la placa queda como punto de partida.</summary>
    public void Start()
    {
        _gpu.Sample();
        _cpu = CpuTime();
        _clock.Restart();
    }

    /// <summary>Procesador desde la lectura anterior.</summary>
    public double Cpu()
    {
        var now = CpuTime();
        double percent = SkinCostRules.CpuPercent(now - _cpu, _clock.Elapsed, Environment.ProcessorCount);
        _cpu = now;
        _clock.Restart();
        return percent;
    }

    /// <summary>Placa de video desde <see cref="Start"/>, o null si no se puede leer.</summary>
    public double? Gpu()
    {
        var sample = _gpu.Sample();
        if (sample is not { HasGpu: true }) return null;
        return sample.Programs.FirstOrDefault(p => p.Pids.Contains(Environment.ProcessId))?.Gpu ?? 0;
    }

    private static TimeSpan CpuTime()
    {
        using var me = Process.GetCurrentProcess();
        return me.TotalProcessorTime;
    }

    public void Dispose() => _gpu.Dispose();
}
