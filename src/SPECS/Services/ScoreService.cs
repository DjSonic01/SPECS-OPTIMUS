using Specs.Models;

namespace Specs.Services;

/// <summary>Computes 0-100 sub-scores and an overall score, with plain-language recommendations.</summary>
public static class ScoreService
{
    public static SystemScore Compute(
        List<StorageDevice> storage,
        CpuBenchmarkResult? cpuBench,
        RamBenchmarkResult? ramBench,
        DiskBenchmarkResult? diskBench)
    {
        var entries = new List<ScoreEntry>();
        var recs = new List<Recommendation>();

        entries.Add(CpuScore(cpuBench, recs));
        entries.Add(RamScore(ramBench, recs));
        entries.Add(StorageScore(storage, diskBench, recs));
        entries.Add(GpuScore(recs));
        entries.Add(WindowsConfigScore(storage, recs));

        double overall = entries.Average(e => e.Score);
        return new SystemScore
        {
            Overall = Math.Round(overall, 1),
            Entries = entries,
            Recommendations = recs
        };
    }

    private static ScoreEntry CpuScore(CpuBenchmarkResult? bench, List<Recommendation> recs)
    {
        var cpu = Wmi.First("SELECT NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed FROM Win32_Processor");
        int cores = cpu is null ? 2 : Wmi.I32(cpu, "NumberOfCores");
        int mhz = cpu is null ? 2000 : Wmi.I32(cpu, "MaxClockSpeed");

        double score;
        string detail;
        if (bench is not null)
        {
            score = Math.Min(100, bench.MultiCoreScore / 120);   // 12000 multi ≈ 100
            detail = L.F("Un núcleo {0:0} / Multinúcleo {1:0}", bench.SingleCoreScore, bench.MultiCoreScore);
            if (bench.ThrottlingDetected)
            {
                score -= 10;
                recs.Add(new Recommendation { Text = L.F("Se detectó throttling en la CPU (caída del {0:0}% bajo carga). Revisá la refrigeración y el polvo.", bench.ThrottlePercent), Severity = Severity.Warning });
            }
        }
        else
        {
            score = Math.Min(100, cores * 8 + mhz / 100.0);
            detail = L.F("{0} núcleos @ {1:0.0} GHz (ejecutá la prueba de CPU para un puntaje preciso)", cores, mhz / 1000.0);
        }
        if (cores <= 2)
            recs.Add(new Recommendation { Text = "Una CPU de dos núcleos limita la multitarea; conviene actualizar la plataforma.", Severity = Severity.Warning });
        return new ScoreEntry { Name = "CPU", Score = Math.Clamp(score, 0, 100), Detail = detail };
    }

    private static ScoreEntry RamScore(RamBenchmarkResult? bench, List<Recommendation> recs)
    {
        var os = Wmi.First("SELECT TotalVisibleMemorySize FROM Win32_OperatingSystem");
        double totalGb = os is null ? 4 : Wmi.U64(os, "TotalVisibleMemorySize") / 1048576.0;

        double score = totalGb switch
        {
            >= 64 => 100, >= 32 => 92, >= 16 => 80, >= 8 => 55, >= 4 => 30, _ => 15
        };
        string detail = L.F("{0:0} GB instalados", totalGb);
        if (bench is not null)
        {
            detail += L.F(", {0:0.0} GB/s de copia, {1:0} ns de latencia", bench.CopyBandwidthGBps, bench.LatencyNs);
            if (bench.CopyBandwidthGBps < 10) score -= 10;
        }

        if (totalGb < 16)
            recs.Add(new Recommendation { Text = L.F("Solo {0:0} GB de RAM — ampliá a 16 GB o más para mejorar la multitarea.", totalGb), Severity = totalGb < 8 ? Severity.Critical : Severity.Warning });

        // XMP hint: modules rated faster than configured
        var m = Wmi.First("SELECT Speed, ConfiguredClockSpeed FROM Win32_PhysicalMemory");
        if (m is not null)
        {
            int rated = Wmi.I32(m, "Speed"), configured = Wmi.I32(m, "ConfiguredClockSpeed");
            if (rated > 0 && configured > 0 && configured < rated - 100)
                recs.Add(new Recommendation { Text = L.F("La RAM funciona a {0} MT/s pero admite {1} MT/s — activá XMP/EXPO en el BIOS.", configured, rated), Severity = Severity.Warning });
        }
        return new ScoreEntry { Name = "RAM", Score = Math.Clamp(score, 0, 100), Detail = detail };
    }

    private static ScoreEntry StorageScore(List<StorageDevice> storage, DiskBenchmarkResult? bench, List<Recommendation> recs)
    {
        if (storage.Count == 0)
            return new ScoreEntry { Name = "Almacenamiento", Score = 50, Detail = "No se detectaron unidades" };

        var system = storage.FirstOrDefault(d => d.DriveLetters.Contains("C:")) ?? storage[0];
        double score = system.IsNvme ? 95 : system.IsSsd ? 80 : 40;

        double worstHealth = storage.Where(d => d.HealthPercent >= 0).Select(d => d.HealthPercent).DefaultIfEmpty(100).Min();
        score = score * 0.5 + worstHealth * 0.5;

        foreach (var d in storage.Where(d => d.HealthSeverity is Severity.Warning or Severity.Critical))
            recs.Add(new Recommendation
            {
                Text = L.F("Salud reducida en {0}: {1}", d.Model, string.Join(" ", d.HealthNotes.Take(2))),
                Severity = d.HealthSeverity
            });

        if (!system.IsSsd)
            recs.Add(new Recommendation { Text = "La unidad del sistema es un disco rígido — pasar a un SSD es la mayor mejora de velocidad posible.", Severity = Severity.Warning });

        foreach (var v in storage.SelectMany(d => d.Volumes).Where(v => v.TotalBytes > 0 && v.UsedPercent > 90))
            recs.Add(new Recommendation { Text = L.F("El volumen {0} está al {1:0}% — liberá espacio para cuidar el rendimiento y la vida útil del SSD.", v.DriveLetter, v.UsedPercent), Severity = Severity.Warning });

        string detail = L.F("{0}, peor salud {1:0}%", system.TypeDisplay, worstHealth);
        if (bench is not null) detail += L.F(", lectura sec. {0}", Format.MbPerSec(bench.SeqReadMBps));
        return new ScoreEntry { Name = "Almacenamiento", Score = Math.Clamp(score, 0, 100), Detail = detail };
    }

    private static ScoreEntry GpuScore(List<Recommendation> recs)
    {
        double best = 20;
        string detail = "Sin GPU dedicada";
        bool bestIsIntegrated = true;

        foreach (var gpu in Wmi.Query("SELECT Name, AdapterRAM FROM Win32_VideoController"))
        {
            string raw = Wmi.Str(gpu, "Name");
            string name = raw.ToUpperInvariant();
            if (name.Length == 0 || name.Contains("BASIC DISPLAY") || name.Contains("REMOTE DISPLAY")) continue;

            // Intel iGPUs and AMD APU graphics; "Radeon (TM) Graphics" without RX/Pro is an APU.
            bool integrated =
                name.Contains("UHD") || name.Contains("HD GRAPHICS") || name.Contains("IRIS") ||
                (name.Contains("RADEON") && name.Contains("GRAPHICS") && !name.Contains("RX") && !name.Contains("PRO"));

            double s =
                name.Contains("RTX 40") || name.Contains("RTX 50") || name.Contains("RX 7") ? 98 :
                name.Contains("RTX 30") || name.Contains("RX 6") ? 90 :
                name.Contains("RTX 20") || name.Contains("GTX 16") || name.Contains("RX 5") ? 75 :
                name.Contains("GTX") || name.Contains("RX ") ? 60 :
                name.Contains("ARC") ? 70 :
                // Workstation / compute parts — discrete, but not gaming-tier.
                name.Contains("QUADRO") || name.Contains("NVIDIA RTX A") || name.Contains("RADEON PRO") ||
                name.Contains("FIREPRO") || name.Contains("TESLA") ? 55 :
                name.Contains("IRIS") ? 45 :
                name.Contains("UHD") || name.Contains("HD GRAPHICS") ? 30 :
                integrated ? 40 :   // AMD APU
                35;                 // unrecognised discrete part

            if (s > best) { best = s; detail = raw; bestIsIntegrated = integrated; }
        }

        // Key the advice off what the GPU *is*, not off its score — an unrecognised
        // workstation card must not be reported as integrated graphics.
        if (bestIsIntegrated && best > 20)
            recs.Add(new Recommendation { Text = "Solo gráficos integrados — alcanza para ofimática, limitado para juegos o cómputo con GPU.", Severity = Severity.None });
        return new ScoreEntry { Name = "GPU", Score = best, Detail = detail };
    }

    private static ScoreEntry WindowsConfigScore(List<StorageDevice> storage, List<Recommendation> recs)
    {
        double score = 100;
        var details = new List<string>();

        // Old build?
        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            if (int.TryParse(key?.GetValue("CurrentBuildNumber")?.ToString(), out int build))
            {
                details.Add(L.F("Compilación {0}", build));
                if (build < 19045) // < Win10 22H2
                {
                    score -= 20;
                    recs.Add(new Recommendation { Text = "La compilación de Windows está desactualizada — instalá las actualizaciones.", Severity = Severity.Warning });
                }
            }
        }
        catch (Exception ex) { Log.Once("Score: Windows build", ex); }

        // TRIM off on SSD systems
        if (storage.Any(d => d.IsSsd && d.TrimEnabled == false))
        {
            score -= 15;
            recs.Add(new Recommendation { Text = "TRIM está desactivado. Activalo con: fsutil behavior set DisableDeleteNotify 0", Severity = Severity.Warning });
        }

        // Power plan
        var plan = Wmi.First("SELECT ElementName FROM Win32_PowerPlan WHERE IsActive = TRUE", @"root\cimv2\power");
        if (plan is not null)
        {
            string name = Wmi.Str(plan, "ElementName");
            details.Add(L.T(name));
            if (name.Contains("saver", StringComparison.OrdinalIgnoreCase) || name.Contains("ahorro", StringComparison.OrdinalIgnoreCase) || name.Contains("economi", StringComparison.OrdinalIgnoreCase))
            {
                score -= 10;
                recs.Add(new Recommendation { Text = "Plan de ahorro de energía activo — cambiá a Equilibrado/Alto rendimiento para máxima velocidad.", Severity = Severity.None });
            }
        }

        // BIOS age
        var bios = Wmi.First("SELECT ReleaseDate FROM Win32_BIOS");
        var biosDate = bios is null ? null : Wmi.Date(bios, "ReleaseDate");
        if (biosDate is not null && (DateTime.Now - biosDate.Value).TotalDays > 5 * 365)
            recs.Add(new Recommendation { Text = L.F("El BIOS es de {0:MM/yyyy} — buscá actualizaciones de firmware en el sitio del fabricante.", biosDate), Severity = Severity.None });

        return new ScoreEntry { Name = "Configuración de Windows", Score = Math.Clamp(score, 0, 100), Detail = string.Join(", ", details) };
    }
}
