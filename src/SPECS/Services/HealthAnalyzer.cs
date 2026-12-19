using Specs.Models;

namespace Specs.Services;

/// <summary>Turns SMART / reliability data into Health %, Remaining Life %, Performance % and a rating.</summary>
public static class HealthAnalyzer
{
    public static void Analyze(StorageDevice d)
    {
        double health = 100;
        var notes = d.HealthNotes;

        // --- structural defects (both SSD & HDD) ---
        if (d.ReallocatedSectors is > 0)
        {
            double penalty = Math.Min(40, 5 + Math.Log10(d.ReallocatedSectors.Value + 1) * 12);
            health -= penalty;
            notes.Add(L.F("{0:N0} sectores reasignados reducen la salud.", d.ReallocatedSectors));
        }
        if (d.PendingSectors is > 0)
        {
            health -= Math.Min(30, 10 + Math.Log10(d.PendingSectors.Value + 1) * 10);
            notes.Add(L.F("{0:N0} sectores pendientes — hacé copia de seguridad de los datos importantes.", d.PendingSectors));
        }
        if (d.UncorrectableErrors is > 0)
        {
            health -= Math.Min(30, 8 + Math.Log10(d.UncorrectableErrors.Value + 1) * 10);
            notes.Add(L.F("Se detectaron {0:N0} sectores no corregibles.", d.UncorrectableErrors));
        }
        if (d.MediaErrors is > 0)
        {
            health -= Math.Min(20, 5 + Math.Log10(d.MediaErrors.Value + 1) * 8);
            notes.Add(L.F("Se informaron {0:N0} errores de medio.", d.MediaErrors));
        }

        // --- SSD wear ---
        double? lifeUsed = d.PercentageUsed;
        if (d.IsSsd && lifeUsed is not null)
        {
            double remaining = Math.Max(0, 100 - lifeUsed.Value);
            d.RemainingLifePercent = d.RemainingLifePercent < 0 ? remaining : d.RemainingLifePercent;
            if (lifeUsed > 5) notes.Add(L.F("Desgaste del SSD: se usó el {0:0}% de la resistencia nominal.", lifeUsed));
            health -= Math.Max(0, (lifeUsed.Value - 10) * 0.5); // wear starts counting past 10%
        }
        if (d.AvailableSparePercent is < 50)
        {
            health -= 25;
            notes.Add(L.F("Pocos bloques de reserva disponibles ({0:0}%).", d.AvailableSparePercent));
        }

        // --- SMART verdict from the drive itself ---
        if ((d.SmartStatus.Contains("FAIL", StringComparison.OrdinalIgnoreCase) || d.SmartStatus.Contains("FALLA", StringComparison.OrdinalIgnoreCase)))
        {
            health = Math.Min(health, 15);
            notes.Add(L.T("El firmware de la unidad predice una falla inminente. Reemplazá esta unidad."));
        }

        // --- age (gentle) ---
        if (d.PowerOnHours is > 40000 && !d.IsSsd)
        {
            health -= Math.Min(15, (d.PowerOnHours.Value - 40000) / 4000.0);
            notes.Add(L.F("Uso prolongado: {0:N0} horas de encendido.", d.PowerOnHours));
        }

        d.HealthPercent = Math.Clamp(health, 0, 100);
        if (d.RemainingLifePercent < 0)
            d.RemainingLifePercent = d.IsSsd && lifeUsed is null ? -1 : d.HealthPercent;

        // Performance estimate: temperature + pending sectors + interface
        double perf = 100;
        if (d.TemperatureC is > 65) { perf -= 25; notes.Add(L.F("La temperatura alta ({0:0}°C) puede provocar limitación de rendimiento.", d.TemperatureC)); }
        else if (d.TemperatureC is > 55) perf -= 10;
        if (d.PendingSectors is > 0) perf -= 20;
        if (d.TrimEnabled == false && d.IsSsd) { perf -= 10; notes.Add(L.T("TRIM está desactivado — activalo para mantener el rendimiento del SSD.")); }
        d.PerformancePercent = Math.Clamp(perf, 0, 100);

        (d.HealthSeverity, d.HealthLabel) = d.HealthPercent switch
        {
            >= 90 => (Severity.Excellent, "Excelente"),
            >= 70 => (Severity.Good, "Bueno"),
            >= 40 => (Severity.Warning, "Advertencia"),
            _ => (Severity.Critical, "Crítico")
        };

        if (notes.Count == 0) notes.Add(L.T("No se detectaron anomalías SMART."));
    }

    /// <summary>Estimated remaining lifespan text for SSDs based on wear rate.</summary>
    public static string EstimateLifespan(StorageDevice d)
    {
        if (!d.IsSsd || d.PercentageUsed is null || d.PowerOnHours is null or 0)
            return "—";
        double used = Math.Max(0.1, d.PercentageUsed.Value);
        double hoursPerPercent = d.PowerOnHours.Value / used;
        double remainingHours = hoursPerPercent * (100 - used);
        double years = remainingHours / (24 * 365);
        return years > 20 ? "> 20 años al ritmo actual" : L.F("≈ {0:0.#} años al ritmo de uso actual", years);
    }
}
