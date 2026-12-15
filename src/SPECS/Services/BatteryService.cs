using Specs.Models;

namespace Specs.Services;

public static class BatteryService
{
    public static InfoGroup? Collect()
    {
        var bat = Wmi.First("SELECT * FROM Win32_Battery");
        if (bat is null) return null; // desktop

        var g = new InfoGroup("Batería", "");
        g.Add("Name", Wmi.Str(bat, "Name"));
        g.Add("Estado", BatteryStatus(Wmi.I32(bat, "BatteryStatus")));
        g.Add("Nivel de carga", $"{Wmi.I32(bat, "EstimatedChargeRemaining")} %");
        var mins = Wmi.I32(bat, "EstimatedRunTime");
        g.AddIf(mins > 0 && mins < 10000, "Tiempo restante", $"{mins / 60}h {mins % 60}m");
        g.Add("Química", Chemistry(Wmi.I32(bat, "Chemistry")));

        // Design vs full-charge capacity from root\wmi (works on most laptops)
        ulong design = 0, full = 0;
        var bs = Wmi.First("SELECT * FROM BatteryStaticData", @"root\wmi");
        if (bs is not null)
        {
            design = Wmi.U64(bs, "DesignedCapacity");
            g.Add("Fabricante", Wmi.Str(bs, "ManufactureName"));
            g.Add("Número de serie", Wmi.Str(bs, "SerialNumber"));
            var cc = Wmi.U64(bs, "CycleCount");
            g.AddIf(cc > 0, "Ciclos de carga", cc.ToString());
        }
        var bfc = Wmi.First("SELECT FullChargedCapacity FROM BatteryFullChargedCapacity", @"root\wmi");
        if (bfc is not null) full = Wmi.U64(bfc, "FullChargedCapacity");

        if (design > 0 && full > 0)
        {
            double healthPct = Math.Min(100, 100.0 * full / design);
            double wear = 100 - healthPct;
            g.Add("Capacidad de diseño", $"{design:N0} mWh");
            g.Add("Capacidad a carga completa", $"{full:N0} mWh");
            g.Add("Salud de la batería", $"{healthPct:0.0} %",
                healthPct >= 80 ? Severity.Good : healthPct >= 60 ? Severity.Warning : Severity.Critical);
            g.Add("Nivel de desgaste", $"{wear:0.0} %");
        }
        else
        {
            g.Add("Salud de la batería", "Esta plataforma no informa datos de capacidad");
        }
        return g;
    }

    private static string BatteryStatus(int s) => s switch
    {
        1 => "Descargando",
        2 => "Conectada a la corriente",
        3 => "Carga completa",
        4 => "Baja",
        5 => "Crítico",
        6 => "Cargando",
        7 => "Cargando (alta)",
        8 => "Cargando (baja)",
        9 => "Cargando (crítica)",
        11 => "Carga parcial",
        _ => "Desconocido"
    };

    private static string Chemistry(int c) => c switch
    {
        1 => "Otro", 2 => "Desconocido", 3 => "Plomo-ácido", 4 => "NiCd", 5 => "NiMH",
        6 => "Ion de litio", 7 => "Zinc-aire", 8 => "Polímero de litio", _ => "—"
    };
}
