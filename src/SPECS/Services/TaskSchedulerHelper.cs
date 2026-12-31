using System.Diagnostics;
using System.IO;
using Specs.Core;

namespace Specs.Services;

/// <summary>Programador de tareas de Windows (schtasks.exe).</summary>
public static class TaskSchedulerHelper
{
    public const string Prefix = "SPECS-Energia-";
    public const string CleanupTask = Prefix + "Limpieza";

    public static string PlanTask(string id) => Prefix + id;

    public static bool Exists(string name) => Run($"/Query /TN \"{name}\"", out _) == 0;

    public static bool Delete(string name)
    {
        int code = Run($"/Delete /TN \"{name}\" /F", out var output);
        if (code != 0) Log.Info($"Task delete {name} ({code}): {output.Trim()}");
        return code == 0;
    }

    public static bool CreateFromXml(string name, string xml)
    {
        if (PowerActionService.TestMode) { Log.Info($"PRUEBA: crear tarea {name}: {xml.ReplaceLineEndings("")}"); return true; }
        string tmp = "", folder = "";
        try
        {
            // Con permisos de administrador, en una carpeta donde nadie más pueda cambiar la tarea antes de crearla.
            if (CleanupService.IsAdmin()) folder = SharedSync.NewAdminFolder();
            tmp = Path.Combine(folder != "" ? folder : Path.GetTempPath(), $"specs-task-{Guid.NewGuid():N}.xml");
            File.WriteAllText(tmp, xml, System.Text.Encoding.Unicode);
            // Se abre sin permitir cambios hasta que schtasks la lea.
            using var hold = new FileStream(tmp, FileMode.Open, FileAccess.Read, FileShare.Read);
            int code = Run($"/Create /TN \"{name}\" /XML \"{tmp}\" /F", out var output);
            if (code != 0) Log.Warn($"Task create {name} failed ({code}): {output}");
            return code == 0;
        }
        catch (Exception ex) { Log.Warn($"Task create {name}: {ex.Message}"); return false; }
        finally
        {
            try { if (tmp != "") File.Delete(tmp); } catch { /* queda un temporal en la carpeta del usuario */ }
            try { if (folder != "") Directory.Delete(folder); } catch { /* queda una carpeta temporal vacía */ }
        }
    }

    public static int Run(string args, out string output)
    {
        output = "";
        if (PowerActionService.TestMode && !args.StartsWith("/Query", StringComparison.OrdinalIgnoreCase))
        {
            Log.Info($"PRUEBA: schtasks {args}");
            return 0;
        }
        try
        {
            var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), args)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
            };
            using var p = Process.Start(psi);
            if (p is null) return -1;
            var so = p.StandardOutput.ReadToEndAsync();
            var se = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(15000)) { try { p.Kill(); } catch { /* terminó solo entre la espera y el cierre */ } return -1; }
            output = so.Result + se.Result;
            return p.ExitCode;
        }
        catch (Exception ex) { output = ex.Message; return -1; }
    }
}
