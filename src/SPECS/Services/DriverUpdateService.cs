using System.Management;

namespace Specs.Services;

/// <summary>Actualización de un controlador que ofrece Windows Update.</summary>
public sealed class DriverUpdate
{
    public string UpdateId { get; init; } = "";
    public string Title { get; init; } = "";
    public string Model { get; init; } = "";
    public string Manufacturer { get; init; } = "";
    public string Provider { get; init; } = "";
    public string DriverClass { get; init; } = "";
    public string HardwareId { get; init; } = "";
    public DateTime? Date { get; init; }
    public long SizeBytes { get; init; }
    public bool EulaAccepted { get; init; }
    /// <summary>Objeto IUpdate de Windows Update (se usa para descargarlo e instalarlo).</summary>
    internal object? Com { get; init; }
    public string DateText => Date is { } d ? d.ToString("dd/MM/yyyy") : "—";
}

/// <summary>
/// Busca, descarga e instala controladores con la API oficial de Windows Update (Windows Update Agent, Microsoft):
/// es la misma vía que «Actualizaciones opcionales» de Configuración. Así sólo se instalan controladores firmados y
/// publicados por el fabricante en Windows Update, nunca instaladores bajados de páginas web.
/// Referencia de uso de la API: WuMgr (David Xanatos, GPL-3.0); el código es propio.
/// </summary>
public static class DriverUpdateService
{
    private static object? _session;

    /// <summary>Busca controladores nuevos en Windows Update (puede tardar uno o dos minutos).</summary>
    public static List<DriverUpdate> Search()
    {
        var list = new List<DriverUpdate>();
        var t = Type.GetTypeFromProgID("Microsoft.Update.Session") ?? throw new InvalidOperationException(L.T("Windows Update no está disponible en este equipo."));
        dynamic session = Activator.CreateInstance(t)!;
        session.ClientApplicationID = "SPECS OPTIMUS";
        dynamic searcher = session.CreateUpdateSearcher();
        searcher.ServerSelection = 2;   // ssWindowsUpdate: incluye los controladores opcionales
        searcher.Online = true;
        dynamic result = searcher.Search("IsInstalled=0 and Type='Driver' and IsHidden=0");
        foreach (dynamic u in result.Updates)
        {
            try
            {
                DateTime? date = null;
                try { date = (DateTime)u.DriverVerDate; } catch { /* dato opcional: queda sin fecha */ }
                long size = 0;
                try { size = Convert.ToInt64(u.MaxDownloadSize); } catch { /* dato opcional: queda sin tamaño */ }
                list.Add(new DriverUpdate
                {
                    UpdateId = (string)u.Identity.UpdateID,
                    Title = (string)(u.Title ?? ""),
                    Model = Str(() => u.DriverModel), Manufacturer = Str(() => u.DriverManufacturer),
                    Provider = Str(() => u.DriverProvider), DriverClass = Str(() => u.DriverClass),
                    HardwareId = Str(() => u.DriverHardwareID),
                    Date = date, SizeBytes = size, EulaAccepted = (bool)u.EulaAccepted,
                    Com = u,
                });
            }
            catch (Exception ex) { Log.Warn($"Driver update entry: {ex.Message}"); }
        }
        _session = session;
        Log.Info($"Windows Update: {list.Count} driver updates found");
        return list;
    }

    private static string Str(Func<object?> f)
    {
        try { return (f() as string ?? "").Trim(); } catch { return ""; }
    }

    /// <summary>Asocia cada actualización con el controlador instalado del mismo dispositivo.</summary>
    public static DriverUpdate? MatchFor(DriverInfo d, IEnumerable<DriverUpdate> updates)
    {
        // 1) mismo identificador de hardware (exacto) · 2) el de Windows Update es la versión general del identificador del equipo
        foreach (var u in updates)
            if (u.HardwareId.Length > 0 && d.HardwareIds.Any(h => string.Equals(h, u.HardwareId, StringComparison.OrdinalIgnoreCase))) return u;
        foreach (var u in updates)
            if (u.HardwareId.Length >= 12 && d.HardwareIds.Any(h => h.StartsWith(u.HardwareId + "&", StringComparison.OrdinalIgnoreCase))) return u;
        foreach (var u in updates)
            if (u.Model.Length > 0 && string.Equals(u.Model, d.Device, StringComparison.OrdinalIgnoreCase)) return u;
        return null;
    }

    /// <summary>
    /// Descarga e instala las actualizaciones elegidas. Antes crea un punto de restauración (si la Protección del sistema
    /// está activada). Requiere administrador. Devuelve cuántas se instalaron, si hace falta reiniciar y un resumen.
    /// </summary>
    public static (int installed, int failed, bool reboot, string message) Install(IReadOnlyList<DriverUpdate> updates, IProgress<string> progress)
    {
        if (!CleanupService.IsAdmin()) return (0, updates.Count, false, L.T("Para instalar controladores, abrí SPECS OPTIMUS como administrador."));
        if (_session is null) return (0, updates.Count, false, L.T("Buscá las actualizaciones de nuevo antes de instalar."));
        var ok = updates.Where(u => u.Com is not null && u.EulaAccepted).ToList();
        int needsEula = updates.Count(u => !u.EulaAccepted);
        if (ok.Count == 0)
            return (0, updates.Count, false, needsEula > 0 ? L.T("Ese controlador pide aceptar una licencia: instalalo desde Actualizaciones opcionales de Windows.") : L.T("No hay nada para instalar."));

        progress.Report(L.T("Creando un punto de restauración…"));
        CreateRestorePoint(L.T("SPECS OPTIMUS — antes de actualizar controladores"));

        dynamic session = _session;
        var collType = Type.GetTypeFromProgID("Microsoft.Update.UpdateColl")!;
        dynamic coll = Activator.CreateInstance(collType)!;
        foreach (var u in ok) coll.Add((dynamic)u.Com!);

        progress.Report(L.F("Descargando {0} controlador(es) desde Windows Update…", ok.Count));
        dynamic downloader = session.CreateUpdateDownloader();
        downloader.Updates = coll;
        downloader.Download();

        progress.Report(L.F("Instalando {0} controlador(es)… (la pantalla puede parpadear)", ok.Count));
        dynamic installer = session.CreateUpdateInstaller();
        installer.Updates = coll;
        dynamic result = installer.Install();
        int installed = 0, failed = needsEula;
        for (int i = 0; i < ok.Count; i++)
        {
            int code;
            try { code = (int)result.GetUpdateResult(i).ResultCode; } catch { code = 4; }
            if (code is 2 or 3) installed++; else failed++;   // 2 = correcto, 3 = correcto con errores
        }
        bool reboot = false;
        try { reboot = (bool)result.RebootRequired; } catch (Exception ex) { Log.Warn($"Driver install: no se pudo saber si hace falta reiniciar: {Log.Cause(ex)}"); }
        Log.Info($"Driver install: {installed} ok, {failed} failed, reboot={reboot}");
        string msg = L.F("Se instalaron {0} de {1} controlador(es).", installed, updates.Count)
                     + (failed > 0 ? " " + L.F("{0} no se pudieron instalar.", failed) : "")
                     + (reboot ? " " + L.T("Reiniciá la PC para terminar.") : "");
        return (installed, failed, reboot, msg);
    }

    /// <summary>Punto de restauración del sistema (Windows crea como máximo uno por día; si no puede, se sigue igual).</summary>
    private static void CreateRestorePoint(string description)
    {
        try
        {
            using var mc = new ManagementClass(new ManagementScope(@"\\.\root\default"), new ManagementPath("SystemRestore"), null);
            using var inParams = mc.GetMethodParameters("CreateRestorePoint");
            inParams["Description"] = description;
            inParams["RestorePointType"] = 10;   // DEVICE_DRIVER_INSTALL
            inParams["EventType"] = 100;         // BEGIN_SYSTEM_CHANGE
            using var r = mc.InvokeMethod("CreateRestorePoint", inParams, null);
            Log.Info($"Restore point: {r?["ReturnValue"]}");
        }
        catch (Exception ex) { Log.Warn($"Restore point: {ex.Message}"); }
    }
}
