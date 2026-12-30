using System.Windows.Threading;
using Specs.Core;
using Specs.Models;

namespace Specs.Services;

/// <summary>
/// Limpieza programada: cada día, semana o mes limpia las categorías elegidas (las mismas de «Limpieza»),
/// saltea las que necesitan cerrar un programa abierto (navegadores) o permisos que no tiene, y avisa cuánto liberó.
/// </summary>
public sealed class ScheduledCleanupService
{
    public static readonly string[] Frequencies = { "Diaria", "Semanal", "Mensual" };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMinutes(30) };
    private bool _running;
    public bool IsRunning => _running;

    public static ScheduledCleanupService? Instance { get; private set; }
    public event Action? Finished;

    public ScheduledCleanupService()
    {
        Instance = this;
        if (SafeMode.Active) return;   // la limpieza manual sigue disponible
        _timer.Tick += (_, _) => { if (IsDue()) _ = RunAsync(scheduled: true); };
        _timer.Start();
        // primera comprobación 3 minutos después de abrir (no compite con el arranque de Windows)
        var first = new DispatcherTimer { Interval = TimeSpan.FromMinutes(3) };
        first.Tick += (_, _) => { first.Stop(); if (IsDue()) _ = RunAsync(scheduled: true); };
        first.Start();
    }

    public static TimeSpan Period => AppSettings.Current.CleanScheduleFreq switch
    {
        "Diaria" => TimeSpan.FromDays(1),
        "Mensual" => TimeSpan.FromDays(30),
        _ => TimeSpan.FromDays(7),
    };

    public static bool IsDue() => AppSettings.Current.CleanScheduleEnabled && DateTime.Now - AppSettings.Current.CleanScheduleLast >= Period;

    public static DateTime? NextRun => AppSettings.Current.CleanScheduleEnabled
        ? (AppSettings.Current.CleanScheduleLast == default ? DateTime.Now : AppSettings.Current.CleanScheduleLast + Period) : null;

    /// <summary>Ejecuta la limpieza (programada o desde el atajo «Limpieza rápida»).</summary>
    public async Task<string> RunAsync(bool scheduled)
    {
        if (_running) return "Ya hay una limpieza en curso.";
        _running = true;
        try
        {
            var names = AppSettings.Current.CleanScheduleTargets;
            var (freed, skipped) = await Task.Run(() =>
            {
                long total = 0;
                var skip = new List<string>();
                bool admin = CleanupService.IsAdmin();
                foreach (var t in CleanupService.BuildTargets())
                {
                    bool wanted = names.Count > 0 ? names.Contains(t.Name) : !t.OptIn && !t.HasWarning && !t.RequiresAdmin && t.BlockingProcesses.Length == 0;
                    if (!wanted) continue;
                    if (t.IsBlocked) { skip.Add(L.F("{0} (la carpeta temporal no es segura)", L.T(t.Name))); continue; }
                    if (t.RequiresAdmin && !admin) { skip.Add(L.F("{0} (requiere administrador)", L.T(t.Name))); continue; }
                    if (CleanupService.RunningBlocker(t) is { } b) { skip.Add(L.F("{0} ({1} abierto)", L.T(t.Name), b)); continue; }
                    try { total += CleanupService.Clean(t).freed; }
                    catch (Exception ex) { Log.Warn($"Scheduled clean {t.Name}: {ex.Message}"); }
                }
                return (total, skip);
            });
            string summary = L.F("Se liberaron {0}", Format.Bytes((ulong)Math.Max(0, freed))) + (skipped.Count > 0 ? L.F("; se saltearon {0}: {1}", skipped.Count, string.Join(", ", skipped)) : "") + ".";
            AppSettings.Current.CleanScheduleLast = DateTime.Now;
            AppSettings.Current.CleanScheduleSummary = $"{DateTime.Now:dd/MM/yyyy HH:mm} · {summary}";
            AppSettings.Current.Save();
            Log.Info($"{(scheduled ? "Scheduled" : "Quick")} cleanup: {summary}");
            App.Tray?.Notify(scheduled ? "Limpieza programada" : "Limpieza rápida", summary);
            Finished?.Invoke();
            return summary;
        }
        finally { _running = false; }
    }
}
