using Specs.Core;
using Specs.Models;

namespace Specs.Services;

/// <summary>
/// Fills SMART / reliability data into StorageDevice objects.
/// Sources, in order of preference:
///   1. MSFT_StorageReliabilityCounter  (temp, power-on hours, wear — Win10+)
///   2. MSStorageDriver_FailurePredict* (raw ATA SMART attributes — usually needs admin)
///   3. LibreHardwareMonitor sensors    (handled by SensorService.EnrichStorage)
/// Missing data is left null and shown as "not available".
/// </summary>
public static class SmartService
{
    public static void Enrich(List<StorageDevice> devices)
    {
        EnrichReliabilityCounters(devices);
        EnrichAtaSmart(devices);
    }

    // ---- MSFT_StorageReliabilityCounter --------------------------------

    private static void EnrichReliabilityCounters(List<StorageDevice> devices)
    {
        foreach (var rc in Wmi.Query("SELECT * FROM MSFT_StorageReliabilityCounter", @"root\microsoft\windows\storage"))
        {
            try
            {
                // DeviceId matches MSFT_PhysicalDisk.DeviceId == Win32_DiskDrive.Index
                if (!int.TryParse(Wmi.Str(rc, "DeviceId"), out int id)) continue;
                var dev = devices.FirstOrDefault(d => d.Index == id);
                if (dev is null) continue;

                var temp = Wmi.I32(rc, "Temperature");
                if (temp > 0 && temp < 100) dev.TemperatureC ??= temp;

                var poh = Wmi.U64(rc, "PowerOnHours");
                if (poh > 0) dev.PowerOnHours ??= poh;

                var cycles = Wmi.U64(rc, "StartStopCycleCount");
                if (cycles > 0) dev.PowerCycles ??= cycles;

                var wear = Wmi.I32(rc, "Wear");
                if (wear >= 0 && dev.IsSsd) dev.PercentageUsed ??= wear;

                var readErr = Wmi.U64(rc, "ReadErrorsUncorrected");
                if (readErr > 0) dev.MediaErrors ??= readErr;
            }
            catch (Exception ex) { Log.Warn($"Reliability counter parse: {ex.Message}"); }
        }
    }

    // ---- Raw ATA SMART (root\wmi) --------------------------------------

    private static void EnrichAtaSmart(List<StorageDevice> devices)
    {
        var statusByInstance = Wmi.Query("SELECT * FROM MSStorageDriver_FailurePredictStatus", @"root\wmi")
            .ToDictionary(s => Wmi.Str(s, "InstanceName"), s => Wmi.Bool(s, "PredictFailure"));

        foreach (var data in Wmi.Query("SELECT * FROM MSStorageDriver_FailurePredictData", @"root\wmi"))
        {
            try
            {
                string instance = Wmi.Str(data, "InstanceName");
                var dev = MatchByInstance(devices, instance);
                if (dev is null) continue;

                if (statusByInstance.TryGetValue(instance, out bool predictFail))
                    dev.SmartStatus = predictFail ? "FALLA PREVISTA" : "OK";

                if (data["VendorSpecific"] is not byte[] raw || raw.Length < 362) continue;
                ParseAtaAttributes(dev, raw);
            }
            catch (Exception ex) { Log.Warn($"ATA SMART parse: {ex.Message}"); }
        }
    }

    private static StorageDevice? MatchByInstance(List<StorageDevice> devices, string instance)
    {
        // InstanceName: "SCSI\Disk&Ven_...&Prod_...\4&...&0_0" — compare against PNPDeviceID
        string norm = instance.Replace("_0", "", StringComparison.Ordinal).ToUpperInvariant();
        return devices.FirstOrDefault(d =>
            !string.IsNullOrEmpty(d.PnpId) &&
            norm.StartsWith(d.PnpId.ToUpperInvariant(), StringComparison.Ordinal))
            ?? devices.FirstOrDefault(d =>
                !string.IsNullOrEmpty(d.PnpId) &&
                d.PnpId.ToUpperInvariant().Contains(ExtractProduct(instance)));
    }

    private static string ExtractProduct(string instance)
    {
        var m = System.Text.RegularExpressions.Regex.Match(instance, @"Prod_([^\\&]+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value.ToUpperInvariant() : instance.ToUpperInvariant();
    }

    private static void ParseAtaAttributes(StorageDevice dev, byte[] raw)
    {
        // 512-byte vendor block: 2-byte version, then 30 × 12-byte attribute entries.
        for (int i = 0; i < 30; i++)
        {
            int off = 2 + i * 12;
            if (off + 12 > raw.Length) break;
            byte id = raw[off];
            if (id == 0) continue;

            int current = raw[off + 3];
            int worst = raw[off + 4];
            ulong value = 0;
            for (int b = 0; b < 6; b++)
                value |= (ulong)raw[off + 5 + b] << (8 * b);

            var attr = new SmartAttribute
            {
                Id = id,
                Name = AttributeName(id),
                Current = current,
                Worst = worst,
                RawValue = value,
                Severity = AttributeSeverity(id, value),
            };
            dev.SmartAttributes.Add(attr);

            switch (id)
            {
                case 0x05: dev.ReallocatedSectors ??= value; break;
                case 0x09: dev.PowerOnHours ??= value & 0xFFFFFFFF; break;
                case 0x0C: dev.PowerCycles ??= value; break;
                case 0xC2: dev.TemperatureC ??= value & 0xFF; break;
                case 0xBE: dev.TemperatureC ??= value & 0xFF; break; // airflow temp
                case 0xC5: dev.PendingSectors ??= value; break;
                case 0xC6: dev.UncorrectableErrors ??= value; break;
                case 0xAB: dev.WearLevelCount ??= value; break;      // program fail count on some
                case 0xAD: dev.WearLevelCount ??= value; break;      // wear leveling count (Samsung)
                case 0xCA: if (dev.IsSsd) dev.PercentageUsed ??= 100 - current; break; // percent lifetime remaining (Micron)
                case 0xE7: if (dev.IsSsd && current <= 100) dev.RemainingLifePercent = current; break; // SSD life left
                case 0xF1: dev.HostWrittenTb ??= LbaToTb(value, dev.SectorSize); break;
                case 0xF2: dev.HostReadsTb ??= LbaToTb(value, dev.SectorSize); break;
                case 0xC0: dev.UnsafeShutdowns ??= value & 0xFFFF; break; // power-off retract count
            }
        }
    }

    private static double LbaToTb(ulong lbas, int sectorSize)
    {
        int s = sectorSize > 0 ? sectorSize : 512;
        return lbas * (double)s / 1e12;
    }

    private static Severity AttributeSeverity(byte id, ulong raw) => id switch
    {
        0x05 or 0xC5 or 0xC6 => raw == 0 ? Severity.Excellent : raw < 10 ? Severity.Warning : Severity.Critical,
        0xC2 or 0xBE => (raw & 0xFF) switch
        {
            < 50 => Severity.Good,
            < 60 => Severity.Warning,
            _ => Severity.Critical
        },
        _ => Severity.None
    };

    private static string AttributeName(byte id) => id switch
    {
        0x01 => "Tasa de errores de lectura",
        0x02 => "Rendimiento de transferencia",
        0x03 => "Tiempo de arranque del giro",
        0x04 => "Conteo de inicio/parada",
        0x05 => "Sectores reasignados",
        0x07 => "Tasa de errores de búsqueda",
        0x08 => "Rendimiento del tiempo de búsqueda",
        0x09 => "Horas de encendido",
        0x0A => "Reintentos de giro",
        0x0B => "Reintentos de calibración",
        0x0C => "Ciclos de encendido",
        0xA7 => "Modo de protección SSD",
        0xA8 => "Errores PHY SATA",
        0xAA => "Espacio de reserva disponible",
        0xAB => "Fallas de programación",
        0xAC => "Fallas de borrado",
        0xAD => "Nivelación de desgaste",
        0xAE => "Cortes de energía inesperados",
        0xB1 => "Delta de rango de desgaste",
        0xB3 => "Bloques de reserva usados",
        0xB5 => "Total de fallas de programación",
        0xB6 => "Total de fallas de borrado",
        0xB7 => "Bloques defectuosos en uso",
        0xB8 => "Errores de extremo a extremo",
        0xBB => "Errores no corregibles informados",
        0xBC => "Tiempo de espera de comandos",
        0xBD => "Escrituras a altura excesiva",
        0xBE => "Temperatura del flujo de aire",
        0xBF => "Tasa de errores por impacto (G-Sense)",
        0xC0 => "Retracciones por apagado",
        0xC1 => "Ciclos de carga del cabezal",
        0xC2 => "Temperatura",
        0xC3 => "Recuperados por ECC de hardware",
        0xC4 => "Eventos de reasignación",
        0xC5 => "Sectores pendientes",
        0xC6 => "Sectores no corregibles",
        0xC7 => "Errores CRC UltraDMA",
        0xC8 => "Tasa de errores de escritura",
        0xCA => "Errores de marca de dirección / % de vida usada",
        0xE7 => "Vida restante del SSD",
        0xE8 => "Espacio de reserva disponible",
        0xE9 => "Indicador de desgaste / escrituras NAND",
        0xEA => "Escrituras totales del host (fabricante)",
        0xF1 => "Escrituras totales del host",
        0xF2 => "Lecturas totales del host",
        0xF9 => "Escrituras NAND totales",
        _ => L.F("Atributo del fabricante 0x{0:X2}", id)
    };
}
