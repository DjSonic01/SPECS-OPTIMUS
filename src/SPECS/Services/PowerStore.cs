using System.IO;
using System.Text.Json;
using Specs.Core;

namespace Specs.Services;

public sealed class PowerHistoryEntry
{
    public DateTime Date { get; set; }
    public PowerAction Action { get; set; }
    /// <summary>Programado, Condición, Línea de comandos o Ahora mismo.</summary>
    public string Origin { get; set; } = "";
    /// <summary>hecho, cancelado, pospuesto, tarde, prueba o no se completó.</summary>
    public string Result { get; set; } = "";
}

public sealed class PowerData
{
    public List<PowerPlan> Plans { get; set; } = new();
    public List<PowerHistoryEntry> History { get; set; } = new();
}

/// <summary>Planes e historial en %APPDATA%\SPECS\energia.json, compartido entre procesos.</summary>
public sealed class PowerStore(string path)
{
    private const int Keep = 30;

    public static PowerStore Default { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SPECS", "energia.json"));

    /// <summary>Fecha del archivo, para notar cambios de otros procesos.</summary>
    public DateTime Stamp => File.GetLastWriteTimeUtc(path);

    /// <summary>null si no se pudo leer, que no es lo mismo que no haber nada.</summary>
    public PowerData? Load()
    {
        try { return Locked(Read); }
        catch (Exception ex) { Log.Warn($"Energía, lectura: {ex.Message}"); return null; }
    }

    /// <summary>Lee, cambia y guarda sin que otro proceso se meta en el medio. False si no se pudo.</summary>
    public bool Update(Action<PowerData> change)
    {
        try
        {
            return Locked(() =>
            {
                var data = Read();
                change(data);
                data.History = data.History.Take(Keep).ToList();
                // Los planes desactivados más viejos se descartan.
                // Salvo los que tienen una tarea elevada todavía sin borrar.
                var old = data.Plans.Where(p => !p.Enabled && !(p.TaskRegistered && PowerRules.NeedsAdmin(p.Action))).SkipLast(Keep).ToHashSet();
                data.Plans.RemoveAll(old.Contains);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                var tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
                File.Move(tmp, path, overwrite: true);
                return true;
            });
        }
        catch (Exception ex) { Log.Warn($"Energía, guardado: {ex.Message}"); return false; }
    }

    /// <summary>False si no se pudo leer; con true, plan es null si no existe.</summary>
    public bool TryFind(string id, out PowerPlan? plan)
    {
        var data = Load();
        plan = data?.Plans.FirstOrDefault(p => p.Id == id);
        return data is not null;
    }

    /// <summary>Anota en el historial y, si hay plan, en su último resultado.</summary>
    public void Record(PowerAction action, string origin, string result, string? planId = null, Action<PowerPlan>? change = null)
        => Update(d =>
        {
            var now = DateTime.Now;
            d.History.Insert(0, new PowerHistoryEntry { Date = now, Action = action, Origin = origin, Result = result });
            if (d.Plans.FirstOrDefault(p => p.Id == planId) is { } p)
            {
                p.LastRun = now;
                p.LastResult = result;
                change?.Invoke(p);
            }
        });

    private PowerData Read()
    {
        if (!File.Exists(path)) return new PowerData();
        var json = File.ReadAllText(path); // si falla la lectura, se propaga: no se pisa el archivo
        try
        {
            var d = JsonSerializer.Deserialize<PowerData>(json) ?? new PowerData();
            d.Plans = d.Plans?.Where(p => p is not null).ToList() ?? new();
            d.History = d.History?.Where(h => h is not null).ToList() ?? new();
            foreach (var p in d.Plans)
            {
                p.Id ??= ""; p.RunBefore ??= ""; p.LastResult ??= ""; p.Days ??= new();
                p.Conditions = p.Conditions?.Where(c => c is not null).ToList() ?? new();
                foreach (var c in p.Conditions) c.Process ??= "";
            }
            // El archivo lo puede editar cualquiera: lo que no esté bien armado no entra.
            if (d.Plans.RemoveAll(p => PowerRules.CheckShape(p) is not null) is > 0 and var dropped)
                Log.Warn($"Energía: se descartaron {dropped} programaciones dañadas.");
            return d;
        }
        catch (JsonException ex)
        {
            Log.Warn($"Energía, archivo dañado: {ex.Message}");
            File.Move(path, path + ".danado", overwrite: true);
            return new PowerData();
        }
    }

    private static T Locked<T>(Func<T> f)
    {
        using var m = SharedSync.Mutex("SPECS-Energia-Datos");
        try { if (!m.WaitOne(TimeSpan.FromSeconds(5))) throw new TimeoutException("Datos en uso por otro proceso."); }
        catch (AbandonedMutexException) { /* el otro proceso se cerró a mitad: el turno ya es de este */ }
        try { return f(); }
        finally { m.ReleaseMutex(); }
    }
}
