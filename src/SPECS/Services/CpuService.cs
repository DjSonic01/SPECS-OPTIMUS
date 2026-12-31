using System.Runtime.InteropServices;
using Microsoft.Win32;
using Specs.Models;

namespace Specs.Services;

public static class CpuService
{
    public static InfoGroup Collect()
    {
        var g = new InfoGroup("Procesador", "");
        var cpu = Wmi.First("SELECT * FROM Win32_Processor");
        if (cpu is null)
        {
            g.Add("Estado", "Información de CPU no disponible", Severity.Warning);
            return g;
        }

        string name = Wmi.Str(cpu, "Name");
        int cores = Wmi.I32(cpu, "NumberOfCores");
        int threads = Wmi.I32(cpu, "NumberOfLogicalProcessors");
        int maxMhz = Wmi.I32(cpu, "MaxClockSpeed");
        int curMhz = Wmi.I32(cpu, "CurrentClockSpeed");
        int l2 = Wmi.I32(cpu, "L2CacheSize");
        int l3 = Wmi.I32(cpu, "L3CacheSize");

        g.Add("Modelo", name);
        g.Add("Fabricante", Wmi.Str(cpu, "Manufacturer"));
        g.Add("Arquitectura", RuntimeInformation.OSArchitecture.ToString());
        g.Add("Zócalo", Wmi.Str(cpu, "SocketDesignation"));
        g.Add("Generación", GuessGeneration(name));
        g.Add("Núcleos / Hilos", L.F("{0} núcleos / {1} hilos", cores, threads));
        g.Add("Frecuencia base", $"{maxMhz / 1000.0:0.00} GHz");
        g.Add("Frecuencia actual", $"{curMhz / 1000.0:0.00} GHz");
        g.Add("Frecuencia máxima", $"{ReadMaxBoostMhz() ?? maxMhz:0} MHz");
        g.AddIf(l2 > 0, "Caché L2", $"{l2 / 1024.0:0.##} MB");
        g.AddIf(l3 > 0, "Caché L3", $"{l3 / 1024.0:0.##} MB");
        g.Add("Virtualización (firmware)", Wmi.Bool(cpu, "VirtualizationFirmwareEnabled") ? "Activado" : "Desactivada / no informada");
        g.Add("Conjuntos de instrucciones", DetectInstructionSets());
        g.Add("Carga de CPU", $"{Wmi.I32(cpu, "LoadPercentage")} %");
        g.Add("Descripción", Wmi.Str(cpu, "Description"));
        g.Add("ID del procesador", Wmi.Str(cpu, "ProcessorId"));
        return g;
    }

    private static double? ReadMaxBoostMhz()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            return key?.GetValue("~MHz") is int mhz ? mhz : null;
        }
        catch (Exception ex) { Log.Once("CPU base clock", ex); return null; }
    }

    private static string GuessGeneration(string name)
    {
        try
        {
            // Intel: "12th Gen Intel(R) Core(TM) i7-12700H" or i7-9750H style
            var m = System.Text.RegularExpressions.Regex.Match(name, @"(\d+)(?:th|st|nd|rd)\s+Gen");
            if (m.Success) return L.F("{0}.ª generación (Intel)", m.Groups[1].Value);
            m = System.Text.RegularExpressions.Regex.Match(name, @"i[3579]-(\d{4,5})");
            if (m.Success)
            {
                var digits = m.Groups[1].Value;
                var gen = digits.Length == 4 ? digits[..1] : digits[..2];
                return L.F("{0}.ª generación (Intel)", gen);
            }
            // AMD Ryzen: "AMD Ryzen 7 5800X" -> series 5000
            m = System.Text.RegularExpressions.Regex.Match(name, @"Ryzen\s+\d\s+(\d)\d{3}");
            if (m.Success) return L.F("Serie Ryzen {0}000 (AMD)", m.Groups[1].Value);
        }
        catch { /* nombre con otro formato: no se muestra la generación */ }
        return "—";
    }

    private static string DetectInstructionSets()
    {
        var sets = new List<string> { "x86-64", "SSE2" };
        try
        {
            if (System.Runtime.Intrinsics.X86.Sse42.IsSupported) sets.Add("SSE4.2");
            if (System.Runtime.Intrinsics.X86.Aes.IsSupported) sets.Add("AES-NI");
            if (System.Runtime.Intrinsics.X86.Avx.IsSupported) sets.Add("AVX");
            if (System.Runtime.Intrinsics.X86.Avx2.IsSupported) sets.Add("AVX2");
            if (System.Runtime.Intrinsics.X86.Avx512F.IsSupported) sets.Add("AVX-512");
            if (System.Runtime.Intrinsics.X86.Fma.IsSupported) sets.Add("FMA3");
            if (System.Runtime.Intrinsics.X86.Popcnt.IsSupported) sets.Add("POPCNT");
            if (System.Runtime.Intrinsics.X86.Bmi2.IsSupported) sets.Add("BMI2");
        }
        catch { /* lo que se alcanzó a consultar es lo que se muestra */ }
        return string.Join(", ", sets);
    }
}
