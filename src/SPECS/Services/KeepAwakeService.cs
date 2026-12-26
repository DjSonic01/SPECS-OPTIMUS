using System.Windows.Threading;
using Specs.Core;

namespace Specs.Services;

/// <summary>Mantener el equipo despierto. Usar desde el hilo de la interfaz. Se suelta al salir.</summary>
public sealed class KeepAwakeService
{
    public static KeepAwakeService Instance { get; } = new();

    private readonly DispatcherTimer _timer = new();

    public bool Active { get; private set; }
    /// <summary>Hora local de fin; null = hasta que se desactive.</summary>
    public DateTime? Until { get; private set; }
    public bool KeepScreenOn { get; private set; }
    public event Action? Changed;

    private KeepAwakeService() => _timer.Tick += (_, _) => { if (DateTime.Now >= Until) Stop(); };

    public void Start(DateTime? until, bool keepScreenOn)
    {
        PowerActionService.SetAwake(true, keepScreenOn);
        (Active, Until, KeepScreenOn) = (true, until, keepScreenOn);
        _timer.Interval = TimeSpan.FromSeconds(15);
        _timer.IsEnabled = until is not null;
        Log.Info($"Mantener despierto: hasta {until?.ToString("g") ?? "nuevo aviso"} (pantalla: {keepScreenOn}).");
        Changed?.Invoke();
    }

    public void Stop()
    {
        if (!Active) return;
        PowerActionService.SetAwake(false, false);
        (Active, Until) = (false, null);
        _timer.Stop();
        Log.Info("Mantener despierto: desactivado.");
        Changed?.Invoke();
    }
}
