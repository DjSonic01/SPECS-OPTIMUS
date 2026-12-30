namespace Specs.Core;

/// <summary>
/// «Lleva 10 segundos caliente»: se cuentan segundos, no lecturas, porque según haya o no una pantalla abierta las
/// lecturas llegan cada 1 o cada 5 segundos.
/// </summary>
public sealed class HeatTimer
{
    public const double HoldSeconds = 10;
    /// <summary>Si pasa más que esto sin lecturas (suspensión, muestreo detenido), se empieza a contar de nuevo.</summary>
    public const double MaxGapSeconds = 15;

    private DateTime? _since;
    private DateTime _last;
    private bool _told;

    /// <summary>true una sola vez, cuando la temperatura lleva el tiempo pedido en el límite o por encima.</summary>
    public bool Push(double? value, double limit, DateTime now)
    {
        if (_since is not null && (now - _last).TotalSeconds > MaxGapSeconds) Reset();
        _last = now;
        if (value is not { } v || v < limit) { Reset(); return false; }
        _since ??= now;
        if (_told || (now - _since.Value).TotalSeconds < HoldSeconds - 0.5) return false;   // medio segundo de tolerancia del reloj
        _told = true;
        return true;
    }

    public void Reset() { _since = null; _told = false; }
}
