using System.Diagnostics;
using System.IO;
using System.Windows;
using Specs.Core;
using Specs.Views;

namespace Specs.Services;

internal sealed record PowerRequest(PowerAction Action, int Seconds, string Origin)
{
    public bool Force { get; init; }
    public bool OpenSpecs { get; init; }
    /// <summary>Despertar el equipo: se conserva al posponer.</summary>
    public bool WakeToRun { get; init; }
    /// <summary>El plan espera condiciones: si el aviso se cierra sin que nadie lo cancele, vuelve a quedar activo.</summary>
    public bool Conditional { get; init; }
    public string? PlanId { get; init; }
    public string RunBefore { get; init; } = "";
    /// <summary>Si el plan se desactiva desde otro proceso, el aviso se cancela.</summary>
    public bool WatchPlan { get; init; }
    /// <summary>«Probar aviso»: no se ejecuta ni se anota nada.</summary>
    public bool Test { get; init; }
    public Action<int>? Done { get; init; }
}

/// <summary>Aviso, historial y acción: el mismo recorrido para todos los orígenes.</summary>
internal static class PowerFlow
{
    private const string CancelEvent = "SPECS-Energia-Cancelar";
    private static readonly List<(string? Plan, PowerCountdownWindow Window)> Open = new();

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr GetShellWindow();

    public static EventWaitHandle CancelSignal() => SharedSync.Event(CancelEvent);

    /// <summary>Hay algún aviso abierto en este proceso.</summary>
    public static bool AnyOpen => Open.Count > 0;

    /// <summary>
    /// Cierra o reinicia SPECS OPTIMUS a pedido del usuario. Con una cuenta regresiva abierta eso la cancela: si cancelar
    /// pide contraseña, salir también. El cierre de la sesión de Windows y las actualizaciones no pasan por acá.
    /// </summary>
    public static void Leave(Action then)
    {
        if (LeavingAsks) PowerLock.Require(then); else then();
    }

    public static bool LeavingAsks => AnyOpen && PowerLock.AlsoCountdown;

    /// <summary>Se abrió o se cerró un aviso de este proceso.</summary>
    public static event Action? OpenChanged;

    /// <summary>
    /// Cancela los avisos abiertos: los de este proceso en el acto y los de otros por el evento. La tarea termina cuando
    /// los otros procesos tuvieron tiempo de verlo (no esperarla desde el hilo de la interfaz salvo para salir).
    /// </summary>
    public static Task CancelAllWarnings()
    {
        foreach (var o in Open.ToList()) o.Window.Cancel();
        return Task.Run(() =>
        {
            using var e = CancelSignal();
            e.Set();
            Thread.Sleep(700); // los avisos la miran cada 250 ms
            e.Reset();
        });
    }

    public static bool IsOpen(string planId) => Open.Any(o => o.Plan == planId);

    public static void Close(string planId)
    {
        foreach (var o in Open.Where(o => o.Plan == planId).ToList()) o.Window.Cancel();
    }

    public static void Start(PowerRequest r)
    {
        var store = PowerStore.Default;
        var w = new PowerCountdownWindow(r.Action, r.Seconds, r.Test);
        // Si no se puede leer, se sigue: no poder leer no es que lo hayan cancelado.
        if (r.WatchPlan && r.PlanId is { } watched) w.StillValid = () => !store.TryFind(watched, out var p) || p?.Enabled == true;
        w.Postpone = minutes =>
        {
            if (!PowerScheduleService.AddPostponed(PowerRules.Postponed(r.Action, minutes, r.Seconds, r.Force, r.RunBefore, r.OpenSpecs, r.WakeToRun, DateTime.Now)))
                return false;
            Log.Info($"Energía: pospuesto {minutes} min.");
            return true;
        };
        w.Finished += end =>
        {
            int code = 0;
            try
            {
                if (r.Test) return;
                if (end == CountdownEnd.Abandoned)
                {
                    // Se cerró SPECS o la sesión: nadie canceló. El plan queda como estaba.
                    Log.Info("Energía: el aviso se cerró sin respuesta.");
                    if (r.Conditional)
                        store.Update(d => { if (d.Plans.FirstOrDefault(p => p.Id == r.PlanId && p.LastResult != "cancelado") is { } p) p.Enabled = true; });
                    return;
                }
                if (end == CountdownEnd.Run && r.WatchPlan && w.StillValid?.Invoke() == false) end = CountdownEnd.Cancel;
                var result = end switch
                {
                    CountdownEnd.Cancel => "cancelado",
                    CountdownEnd.Late => "tarde",
                    CountdownEnd.Postponed => "pospuesto",
                    _ => PowerActionService.TestMode ? "prueba" : "hecho",
                };
                Log.Info($"Energía: aviso terminado ({result}).");
                // Cancelado desde otro lado: quien canceló ya lo anotó.
                if (end == CountdownEnd.Cancel && r.PlanId is { } gone && store.TryFind(gone, out var old) && old is { Enabled: false, LastResult: "cancelado" }) return;
                // Se anota antes de actuar: el apagado puede cerrar el proceso.
                store.Record(r.Action, r.Origin, result, r.PlanId, p => { if (p.When != PowerWhen.Weekly) p.Enabled = false; });
                if (r.PlanId is { } id && store.TryFind(id, out var done) && done is { Enabled: false, TaskRegistered: true }) PowerScheduleService.DeleteTask(done);
                if (end != CountdownEnd.Run) return;
                var (ok, error) = PowerActionService.Execute(r.Action, r.Force, r.OpenSpecs);
                if (!ok)
                {
                    code = 1;
                    store.Record(r.Action, r.Origin, "no se completó", r.PlanId);
                    Msg.Show(error, "SPECS OPTIMUS", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex) { code = 1; Log.Error("Energía", ex); }
            finally
            {
                Open.RemoveAll(o => o.Window == w);
                OpenChanged?.Invoke();
                if (!r.Test) r.Done?.Invoke(code);
            }
        };
        if (r.Test) w.Closed += (_, _) => r.Done?.Invoke(0);
        Open.Add((r.PlanId, w));
        OpenChanged?.Invoke();
        w.Show();
        w.Activate();
        OpenBefore(r.RunBefore);
    }

    /// <summary>Se abre con explorer.exe para que nunca herede permisos de administrador.</summary>
    private static void OpenBefore(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        // Mismas reglas de caracteres que PowerRules.Validate: el archivo de planes lo puede editar cualquiera.
        if (path.Any(c => c < ' ' || "\"<>|*?".Contains(c)) || PowerRules.IsRemotePath(path) || !Path.IsPathFullyQualified(path) || !(File.Exists(path) || Directory.Exists(path)))
        { Log.Warn("Energía: el programa a abrir antes no existe o la ruta no es válida."); return; }
        if (PowerActionService.TestMode) { Log.Info($"PRUEBA: abrir antes {Path.GetFileName(path)}"); return; }
        // Sin Explorador (modo seguro con consola, por ejemplo), explorer.exe lo abriría con los permisos de este proceso.
        if (CleanupService.IsAdmin() && GetShellWindow() == IntPtr.Zero) { Log.Warn("Energía: no hay Explorador; no se abre el programa."); return; }
        try
        {
            var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            Process.Start(new ProcessStartInfo(explorer, $"\"{path.TrimEnd('\\')}\"") { UseShellExecute = false })?.Dispose();
        }
        catch (Exception ex) { Log.Warn($"Energía, abrir antes: {ex.Message}"); }
    }
}
