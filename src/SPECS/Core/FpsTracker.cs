using System.Diagnostics;

namespace Specs.Core;

/// <summary>Origen de un evento de presentación de cuadro.</summary>
public enum PresentSource { Dxgi, D3D9, Kernel }

/// <summary>
/// Lleva la cuenta de cuadros por proceso a partir de los eventos de presentación (independiente de ETW para poder probarlo).
/// - Prefiere los eventos de la API (DXGI / Direct3D 9: exactamente uno por cuadro) y usa los del núcleo gráfico sólo
///   si el programa no emite de la API (Vulkan / OpenGL en algunos controladores), así nunca cuenta dos veces el mismo cuadro.
/// - Estima el «ahora» en la escala de tiempo de los eventos con el reloj de alta resolución, para que el contador baje
///   a cero si el juego deja de dibujar, aunque Windows entregue los eventos en tandas.
/// No es seguro entre hilos: quien lo use debe sincronizar.
/// </summary>
public sealed class FpsTracker
{
    private sealed class Track
    {
        public readonly FpsMath Math = new(8192);   // 10 s de historial hasta ~800 FPS
        public long Recv = long.MinValue;   // Stopwatch del último evento recibido
        public bool Fresh(long now, double secs) => Recv != long.MinValue && TicksToMs(now - Recv) < secs * 1000 && Math.Count > 1;
    }
    private sealed class Proc
    {
        public readonly Track Api = new(), Krnl = new();
        public string ApiName = "";
        public long LastRecv => Api.Recv > Krnl.Recv ? Api.Recv : Krnl.Recv;
    }

    private readonly Dictionary<int, Proc> _procs = new();

    /// <summary>Segundos sin eventos para dejar de considerar una fuente.</summary>
    public double FreshSeconds { get; init; } = 2.5;

    public static double TicksToMs(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

    public IReadOnlyCollection<int> Pids => _procs.Keys;

    public void OnPresent(int pid, double timestampMs, PresentSource src, long recvTicks)
    {
        if (!_procs.TryGetValue(pid, out var p)) _procs[pid] = p = new Proc();
        var t = src == PresentSource.Kernel ? p.Krnl : p.Api;
        t.Math.Add(timestampMs);
        t.Recv = recvTicks;
        if (src != PresentSource.Kernel) p.ApiName = src == PresentSource.Dxgi ? "DXGI" : "Direct3D 9";
    }

    public bool Has(int pid) => _procs.ContainsKey(pid);

    /// <summary>FPS, tiempo de cuadro, 1 % bajo y API del proceso, o nulos si no está dibujando.</summary>
    public (double? Fps, double? FrameTimeMs, double? Low1, string Api) Evaluate(int pid, long nowTicks)
    {
        if (!_procs.TryGetValue(pid, out var p)) return (null, null, null, "");
        bool api = p.Api.Fresh(nowTicks, FreshSeconds);
        var t = api ? p.Api : p.Krnl.Fresh(nowTicks, FreshSeconds) ? p.Krnl : null;
        if (t is null) return (null, null, null, "");
        // «Ahora» en la escala de los eventos = último cuadro + tiempo transcurrido desde que llegó.
        double now = t.Math.LastTimestamp + Math.Max(0, TicksToMs(nowTicks - t.Recv));
        var fps = t.Math.Fps(now);
        if (fps is null) return (null, null, null, "");
        return (fps, t.Math.FrameTimeMs(now), t.Math.OnePercentLow(now), api ? p.ApiName : "DxgKrnl");
    }

    /// <summary>Olvida los procesos que dejaron de presentar cuadros hace más de <paramref name="idleSeconds"/>.</summary>
    public void Prune(long nowTicks, double idleSeconds = 30)
    {
        foreach (var pid in _procs.Where(kv => TicksToMs(nowTicks - kv.Value.LastRecv) > idleSeconds * 1000).Select(kv => kv.Key).ToList())
            _procs.Remove(pid);
    }

    public void Clear() => _procs.Clear();
}
