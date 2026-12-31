using System.IO;
using System.Text.Json;
using Specs.Core;

namespace Specs.Services;

/// <summary>Damaged: el archivo está pero no se puede leer; vale como «con contraseña y olvidada».</summary>
public enum PowerLockState { None, Set, Damaged }

public enum PowerLockCheck { Ok, Wrong, Blocked, Damaged, Failed }

/// <summary>La contraseña de Apagado programado, en un archivo junto a los planes y compartida entre procesos.</summary>
public sealed class PowerLockStore(string path)
{
    public static PowerLockStore Default { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SPECS", "energia-clave.json"));

    public (PowerLockState State, PowerLockData? Data) Read()
    {
        try { return Locked(ReadFile); }
        catch (Exception ex) { Log.Warn($"Contraseña, lectura: {ex.Message}"); return (PowerLockState.Damaged, null); }
    }

    /// <summary>Solo si no había ninguna.</summary>
    public bool Create(PowerLockData data) => Try(() =>
    {
        if (ReadFile().State != PowerLockState.None) return false;
        Write(data);
        return true;
    });

    /// <summary>Cambia los datos de una contraseña puesta. False si no hay, está dañada o no se pudo guardar.</summary>
    public bool Update(Func<PowerLockData, bool> change) => Try(() =>
    {
        if (ReadFile() is not (PowerLockState.Set, { } data) || !change(data)) return false;
        Write(data);
        return true;
    });

    /// <summary>Prueba una contraseña y anota el resultado: los errores sobreviven a cerrar el programa.</summary>
    public (PowerLockCheck Result, TimeSpan Wait) Verify(string password, DateTime utc)
    {
        try
        {
            return Locked(() =>
            {
                var (state, data) = ReadFile();
                if (state == PowerLockState.Damaged) return (PowerLockCheck.Damaged, TimeSpan.Zero);
                if (data is null) return (PowerLockCheck.Ok, TimeSpan.Zero); // ya no hay contraseña
                var left = PowerLockRules.Remaining(data, utc);
                if (left > TimeSpan.Zero) return (PowerLockCheck.Blocked, left);
                if (PowerLockRules.Matches(data, password))
                {
                    if (data.Failures > 0) { PowerLockRules.Succeed(data); Write(data); }
                    return (PowerLockCheck.Ok, TimeSpan.Zero);
                }
                PowerLockRules.Fail(data, utc);
                Write(data);
                return (PowerLockCheck.Wrong, PowerLockRules.Remaining(data, utc));
            });
        }
        catch (Exception ex) { Log.Warn($"Contraseña, comprobación: {ex.Message}"); return (PowerLockCheck.Failed, TimeSpan.Zero); }
    }

    public bool Delete() => Try(() => { File.Delete(path); return true; });

    private (PowerLockState State, PowerLockData? Data) ReadFile()
    {
        if (!File.Exists(path)) return (PowerLockState.None, null);
        try
        {
            var data = JsonSerializer.Deserialize<PowerLockData>(File.ReadAllText(path));
            if (PowerLockRules.IsValid(data)) return (PowerLockState.Set, data);
        }
        catch (JsonException) { /* dañado: se informa abajo */ }
        return (PowerLockState.Damaged, null); // no se renombra ni se pisa: seguiría sin contraseña
    }

    private void Write(PowerLockData data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(tmp, path, overwrite: true);
    }

    private bool Try(Func<bool> f)
    {
        try { return Locked(f); }
        catch (Exception ex) { Log.Warn($"Contraseña, guardado: {ex.Message}"); return false; }
    }

    private static T Locked<T>(Func<T> f)
    {
        using var m = SharedSync.Mutex("SPECS-Energia-Clave");
        try { if (!m.WaitOne(TimeSpan.FromSeconds(10))) throw new TimeoutException("Datos en uso por otro proceso."); }
        catch (AbandonedMutexException) { /* el otro proceso se cerró a mitad: el turno ya es de este */ }
        try { return f(); }
        finally { m.ReleaseMutex(); }
    }
}
