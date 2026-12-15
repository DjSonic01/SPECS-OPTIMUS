namespace Specs.Core;

/// <summary>
/// Cálculo de FPS a partir de las marcas de tiempo de cada cuadro presentado (en milisegundos).
/// No depende de Windows: se prueba con cuadros simulados.
/// </summary>
public sealed class FpsMath
{
    private readonly double[] _t;      // marcas de tiempo en un búfer circular
    private int _head, _count;

    /// <summary>Ventana para el FPS instantáneo (ms) y para el 1 % más bajo (ms).</summary>
    public double FpsWindowMs { get; init; } = 1000;
    public double LowWindowMs { get; init; } = 10_000;

    public FpsMath(int capacity = 4096) => _t = new double[capacity];

    public int Count => _count;

    public void Add(double timestampMs)
    {
        // Ignora marcas fuera de orden (pueden llegar levemente desordenadas entre hilos).
        if (_count > 0 && timestampMs < Last) return;
        _t[_head] = timestampMs;
        _head = (_head + 1) % _t.Length;
        if (_count < _t.Length) _count++;
    }

    private double At(int i) => _t[(_head - _count + i + _t.Length * 2) % _t.Length];   // 0 = más viejo
    private double Last => At(_count - 1);

    /// <summary>Marca de tiempo del último cuadro recibido.</summary>
    public double LastTimestamp => _count == 0 ? 0 : Last;

    public void Clear() { _head = 0; _count = 0; }

    /// <summary>
    /// FPS promedio en la última ventana: (cuadros − 1) / (último − primero). Así se mide el tiempo real
    /// entre cuadros y no depende de cuándo se consulta. Devuelve null si no hubo cuadros recientes.
    /// </summary>
    public double? Fps(double nowMs)
    {
        if (_count < 2 || nowMs - Last > Math.Max(500, FpsWindowMs * 0.75)) return null;
        double from = Last - FpsWindowMs;
        int first = _count - 1, n = 1;
        while (first > 0 && At(first - 1) >= from) { first--; n++; }
        double span = Last - At(first);
        if (n < 2 || span <= 0) return null;
        return (n - 1) * 1000.0 / span;
    }

    /// <summary>Tiempo de cuadro promedio (ms) en la ventana del FPS.</summary>
    public double? FrameTimeMs(double nowMs) => Fps(nowMs) is { } f && f > 0 ? 1000.0 / f : null;

    /// <summary>
    /// «1 % bajo»: FPS equivalente al promedio del 1 % de cuadros más lentos de los últimos segundos
    /// (la misma definición que usan CapFrameX / PresentMon). Indica tirones aunque el promedio sea alto.
    /// </summary>
    public double? OnePercentLow(double nowMs)
    {
        if (_count < 20 || nowMs - Last > 1500) return null;
        double from = Last - LowWindowMs;
        var frameTimes = new List<double>();
        for (int i = _count - 1; i > 0; i--)
        {
            double a = At(i - 1), b = At(i);
            if (a < from) break;
            frameTimes.Add(b - a);
        }
        if (frameTimes.Count < 20) return null;
        frameTimes.Sort();
        int worst = Math.Max(1, frameTimes.Count / 100);
        double avg = 0;
        for (int i = frameTimes.Count - worst; i < frameTimes.Count; i++) avg += frameTimes[i];
        avg /= worst;
        return avg > 0 ? 1000.0 / avg : null;
    }
}
