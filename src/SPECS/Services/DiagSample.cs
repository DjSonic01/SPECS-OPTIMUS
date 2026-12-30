#if PRUEBAS
using Specs.Core;

namespace Specs.Services;

/// <summary>Datos de ejemplo para ver las pantallas de diagnóstico (SPECS_DIAG_PRUEBA=1). Solo en compilación de pruebas.</summary>
internal static class DiagSample
{
    public static bool Active => Environment.GetEnvironmentVariable("SPECS_DIAG_PRUEBA") == "1";

    public static List<RawEvent> Events()
    {
        var now = DateTime.Now;
        var list = new List<RawEvent>
        {
            new("Microsoft-Windows-WER-SystemErrorReporting", 1001, 2, now.AddDays(-2), ("param1", "0x0000001a (0x41792, 0x0, 0x0, 0x0)"), ("param2", @"C:\Windows\MEMORY.DMP")),
            new("Microsoft-Windows-Kernel-Power", 41, 1, now.AddDays(-2).AddSeconds(-20), ("BugcheckCode", "26")),
            new("disk", 153, 3, now.AddDays(-5), ("", @"\Device\Harddisk1\DR1")),
            new("Microsoft-Windows-Kernel-Power", 41, 1, now.AddDays(-9), ("BugcheckCode", "0")),
            new("Display", 4101, 3, now.AddDays(-12), ("", "nvlddmkm")),
        };
        for (int i = 0; i < 6; i++) list.Add(new("Application Error", 1000, 2, now.AddDays(-i), ("AppName", "editor.exe"), ("ModuleName", "plugin.dll")));
        list.Add(new("Application Hang", 1002, 2, now.AddDays(-20), ("AppName", "reproductor.exe")));
        return list;
    }

    public static async Task RunAsync(TimeSpan duration, IProgress<NetSample> samples, IProgress<NetTarget> target, CancellationToken ct)
    {
        target.Report(new(null, null, true));
        var start = DateTime.Now.AddSeconds(-100);
        for (int i = 0; i < duration.TotalSeconds; i++)
        {
            bool cut = i is >= 55 and < 63;
            double wave = Math.Abs(Math.Sin(i / 4.0));
            samples.Report(new(start.AddSeconds(i), 2 + 3 * wave, cut ? NetDiagRules.Lost : 18 + 14 * wave,
                               i % 5 != 0 ? NetDiagRules.Skipped : cut ? NetDiagRules.Lost : 28 + 8 * wave));
            if (i >= 100) await Task.Delay(1000, ct);
        }
    }
}
#endif
