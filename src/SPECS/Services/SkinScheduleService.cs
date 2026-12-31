using System.Windows.Threading;
using Specs.Core;
using Specs.ViewModels;

namespace Specs.Services;

/// <summary>Pone el tema o skin de día o de noche al cambiar de tramo (lo que se decide está en <see cref="SkinScheduleRules"/>).</summary>
public sealed class SkinScheduleService
{
    private readonly SettingsViewModel _settings;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(30) };
    private DateTime _applied;
    private bool _started;

    public SkinScheduleService(SettingsViewModel settings)
    {
        _settings = settings;
        _timer.Tick += (_, _) => Check();
        settings.MeasuringEnded += Check;
    }

    /// <summary>Un perfil activo que fija la skin: el cambio por hora espera.</summary>
    public Func<bool>? Held { get; set; }

    public void Start() { _started = true; Changed(); }

    /// <summary>Cambió la configuración: se aplica ya lo que toque.</summary>
    public void Changed()
    {
        _applied = default;
        if (AppSettings.Current.SkinSchedule && _started) _timer.Start(); else _timer.Stop();
        Check();
    }

    public void Check()
    {
        var s = AppSettings.Current;
        if (!_started || !s.SkinSchedule || _settings.Measuring || Held?.Invoke() == true) return;
        if (!SkinScheduleRules.TryTime(s.SkinDayAt, out var day) || !SkinScheduleRules.TryTime(s.SkinNightAt, out var night)) return;
        var (isDay, since) = SkinScheduleRules.Current(DateTime.Now, day, night);
        if (since == _applied) return;   // lo elegido a mano vale hasta el próximo tramo
        _applied = since;
        _settings.UseTheme(isDay ? s.SkinDay : s.SkinNight);
    }
}
